using Backend.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Backend.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261226180000_BackfillRecruitmentData")]
public sealed class BackfillRecruitmentData : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO UserProfiles (Id, UserId, CreatedAt)
            SELECT NEWID(), u.Id, SYSUTCDATETIME() FROM Users u
            WHERE u.Role = 'User' AND NOT EXISTS (SELECT 1 FROM UserProfiles p WHERE p.UserId = u.Id);

            INSERT INTO UserSettings (Id, UserId, EmailNotifications, ApplicationUpdates, JobAlerts, RecruiterMessages, MarketingEmails, WeeklyJobDigest, ApplicationStatusNotifications, ProfileVisibility, ShowContactInformation, AllowRecruiterSearch, RecruiterSearchable, CreatedAt)
            SELECT NEWID(), u.Id, 1, 1, 1, 1, 0, 1, 1, 1, 0, 1, 1, SYSUTCDATETIME() FROM Users u
            WHERE u.Role = 'User' AND NOT EXISTS (SELECT 1 FROM UserSettings s WHERE s.UserId = u.Id);

            INSERT INTO ApplicationStatusHistory (Id, ApplicationId, NewStatus, ChangedAt, CreatedAt, Reason)
            SELECT NEWID(), a.Id, a.Status, SYSUTCDATETIME(), SYSUTCDATETIME(), 'Existing status at migration baseline'
            FROM JobApplications a WHERE NOT EXISTS (SELECT 1 FROM ApplicationStatusHistory h WHERE h.ApplicationId = a.Id);

            WITH RawSkills AS (
                SELECT value FROM Jobs CROSS APPLY STRING_SPLIT(Skills, ',')
                UNION ALL SELECT value FROM Jobs CROSS APPLY STRING_SPLIT(PreferredSkills, ',')
                UNION ALL SELECT value FROM UserProfiles CROSS APPLY STRING_SPLIT(Skills, ',')
                UNION ALL SELECT value FROM Resumes CROSS APPLY STRING_SPLIT(ExtractedSkills, ',')
            ), Canonical AS (
                SELECT UPPER(TRIM(value)) AS NormalizedName, MIN(TRIM(value)) AS Name
                FROM RawSkills WHERE LEN(TRIM(value)) BETWEEN 1 AND 150 GROUP BY UPPER(TRIM(value))
            )
            INSERT INTO Skills (Id, Name, NormalizedName, CreatedAt)
            SELECT NEWID(), c.Name, c.NormalizedName, SYSUTCDATETIME() FROM Canonical c
            WHERE NOT EXISTS (SELECT 1 FROM Skills s WHERE s.NormalizedName = c.NormalizedName);

            WITH RawJobSkills AS (
                SELECT j.Id AS JobId, UPPER(TRIM(v.value)) AS NormalizedName, 1 AS Required FROM Jobs j CROSS APPLY STRING_SPLIT(j.Skills, ',') v
                UNION ALL SELECT j.Id, UPPER(TRIM(v.value)), 0 FROM Jobs j CROSS APPLY STRING_SPLIT(j.PreferredSkills, ',') v
            ), Desired AS (
                SELECT r.JobId, s.Id AS SkillId, MAX(r.Required) AS Required FROM RawJobSkills r JOIN Skills s ON s.NormalizedName=r.NormalizedName GROUP BY r.JobId,s.Id
            )
            INSERT INTO JobSkills (JobId, SkillId, IsRequired)
            SELECT d.JobId,d.SkillId,d.Required FROM Desired d WHERE NOT EXISTS (SELECT 1 FROM JobSkills x WHERE x.JobId=d.JobId AND x.SkillId=d.SkillId);

            WITH RawCandidateSkills AS (
                SELECT p.UserId, UPPER(TRIM(v.value)) AS NormalizedName, 1 AS ProfileSource FROM UserProfiles p CROSS APPLY STRING_SPLIT(p.Skills, ',') v
                UNION ALL SELECT r.UserId, UPPER(TRIM(v.value)), 0 FROM Resumes r CROSS APPLY STRING_SPLIT(r.ExtractedSkills, ',') v
            ), Desired AS (
                SELECT r.UserId,s.Id AS SkillId,MAX(r.ProfileSource) AS ProfileSource FROM RawCandidateSkills r JOIN Skills s ON s.NormalizedName=r.NormalizedName GROUP BY r.UserId,s.Id
            )
            INSERT INTO CandidateSkills (UserId,SkillId,Source,UpdatedAt)
            SELECT d.UserId,d.SkillId,CASE WHEN d.ProfileSource=1 THEN 'Profile' ELSE 'Resume' END,SYSUTCDATETIME() FROM Desired d
            WHERE NOT EXISTS (SELECT 1 FROM CandidateSkills x WHERE x.UserId=d.UserId AND x.SkillId=d.SkillId);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Backfilled rows may have been updated by users; retain them on rollback.
    }
}
