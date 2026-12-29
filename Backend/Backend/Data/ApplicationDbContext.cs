using Backend.Models;
using Microsoft.EntityFrameworkCore;
namespace Backend.Data;
public class ApplicationDbContext : DbContext
{
    private readonly IHttpContextAccessor? _httpContext;
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options, IHttpContextAccessor? httpContext = null)
        : base(options)
    {
        _httpContext = httpContext;
    }
    // =====================================================
    // DbSets represents database entities
    // =====================================================
    public DbSet<User> Users { get; set; }
    public DbSet<Company> Companies { get; set; }
    public DbSet<Job> Jobs { get; set; }
    public DbSet<Resume> Resumes { get; set; }
    public DbSet<JobApplication> JobApplications { get; set; }
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<UserProfile> UserProfiles { get; set; }
    public DbSet<SavedJob> SavedJobs { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<UserSettings> UserSettings { get; set; }
    public DbSet<Interview> Interviews { get; set; } = null!;
    public DbSet<Conversation> Conversations { get; set; }
    public DbSet<Message> Messages { get; set; }
    public DbSet<Skill> Skills { get; set; }
    public DbSet<JobSkill> JobSkills { get; set; }
    public DbSet<CandidateSkill> CandidateSkills { get; set; }
    public DbSet<AIAnalysisResult> AIAnalysisResults { get; set; }
    public DbSet<ResumeAnalysisResult> ResumeAnalysisResults { get; set; }
    public DbSet<ApplicationStatusHistory> ApplicationStatusHistory { get; set; }
    public DbSet<AuditLog> AuditLogs { get; set; }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ChangeTracker.DetectChanges();
        var actor = _httpContext?.HttpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        Guid? actorId = Guid.TryParse(actor, out var parsedActor) ? parsedActor : null;
        foreach (var entry in ChangeTracker.Entries<RefreshToken>().Where(e => e.State == EntityState.Added))
            entry.Entity.CreatedByIp = _httpContext?.HttpContext?.Connection.RemoteIpAddress?.ToString();
        foreach (var entry in ChangeTracker.Entries<User>().Where(e => e.State == EntityState.Added && e.Entity.Role == "User").ToList())
        {
            UserProfiles.Add(new UserProfile { UserId = entry.Entity.Id });
            UserSettings.Add(new UserSettings { UserId = entry.Entity.Id });
        }
        foreach (var entry in ChangeTracker.Entries<JobApplication>().Where(e => e.State == EntityState.Added || (e.State == EntityState.Modified && e.Property(x => x.Status).IsModified)).ToList())
        {
            var previous = entry.State == EntityState.Added ? null : entry.Property(x => x.Status).OriginalValue;
            if (previous == entry.Entity.Status) continue;
            ApplicationStatusHistory.Add(new ApplicationStatusHistory { ApplicationId = entry.Entity.Id, PreviousStatus = previous, NewStatus = entry.Entity.Status, ChangedByUserId = actorId });
        }
        foreach (var entry in ChangeTracker.Entries<Company>().Where(e => e.State == EntityState.Modified && e.Property(x => x.ApprovalStatus).IsModified).ToList())
        {
            AuditLogs.Add(new AuditLog { ActorUserId = actorId, Action = "CompanyApprovalStatusChanged", EntityType = "Company", EntityId = entry.Entity.Id, Outcome = entry.Entity.ApprovalStatus });
        }
        await SynchronizeSkillsAsync(cancellationToken);
        return await base.SaveChangesAsync(cancellationToken);
    }

    private async Task SynchronizeSkillsAsync(CancellationToken cancellationToken)
    {
        var jobs = ChangeTracker.Entries<Job>().Where(e => e.State == EntityState.Added || (e.State == EntityState.Modified && (e.Property(x => x.Skills).IsModified || e.Property(x => x.PreferredSkills).IsModified))).Select(e => e.Entity).ToList();
        var profiles = ChangeTracker.Entries<UserProfile>().Where(e => e.State == EntityState.Modified && e.Property(x => x.Skills).IsModified || e.State == EntityState.Added && !string.IsNullOrWhiteSpace(e.Entity.Skills)).Select(e => e.Entity).ToList();
        var resumes = ChangeTracker.Entries<Resume>().Where(e => e.State == EntityState.Added || (e.State == EntityState.Modified && e.Property(x => x.ExtractedSkills).IsModified)).Select(e => e.Entity).ToList();
        if (jobs.Count == 0 && profiles.Count == 0 && resumes.Count == 0) return;

        static IEnumerable<string> Split(string? value) => (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(s => s.Length <= 150).Distinct(StringComparer.OrdinalIgnoreCase);
        async Task<Skill> GetSkill(string name)
        {
            var normalized = name.ToUpperInvariant();
            var skill = Skills.Local.FirstOrDefault(s => s.NormalizedName == normalized) ?? await Skills.FirstOrDefaultAsync(s => s.NormalizedName == normalized, cancellationToken);
            if (skill != null) return skill;
            skill = new Skill { Name = name, NormalizedName = normalized };
            Skills.Add(skill);
            return skill;
        }
        foreach (var job in jobs)
        {
            var desired = new Dictionary<Guid, bool>();
            foreach (var name in Split(job.PreferredSkills)) desired[(await GetSkill(name)).Id] = false;
            foreach (var name in Split(job.Skills)) desired[(await GetSkill(name)).Id] = true;
            var existing = await JobSkills.Where(x => x.JobId == job.Id).ToListAsync(cancellationToken);
            foreach (var link in existing)
            {
                if (desired.Remove(link.SkillId, out var required)) link.IsRequired = required;
                else JobSkills.Remove(link);
            }
            foreach (var link in desired) JobSkills.Add(new JobSkill { JobId = job.Id, SkillId = link.Key, IsRequired = link.Value });
        }
        foreach (var userId in profiles.Select(p => p.UserId).Concat(resumes.Select(r => r.UserId)).Distinct())
        {
            var profile = profiles.LastOrDefault(p => p.UserId == userId) ?? await UserProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
            var resume = resumes.LastOrDefault(r => r.UserId == userId) ?? await Resumes.AsNoTracking().Where(r => r.UserId == userId).OrderByDescending(r => r.UploadedAt).FirstOrDefaultAsync(cancellationToken);
            var desired = new Dictionary<Guid, string>();
            foreach (var name in Split(resume?.ExtractedSkills)) desired[(await GetSkill(name)).Id] = "Resume";
            foreach (var name in Split(profile?.Skills)) desired[(await GetSkill(name)).Id] = "Profile";
            var existing = await CandidateSkills.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
            foreach (var link in existing)
            {
                if (desired.Remove(link.SkillId, out var source)) { link.Source = source; link.UpdatedAt = DateTime.UtcNow; }
                else CandidateSkills.Remove(link);
            }
            foreach (var link in desired) CandidateSkills.Add(new CandidateSkill { UserId = userId, SkillId = link.Key, Source = link.Value });
        }
    }

    //===================================================
    // OnModelCreating me Database rules define hote hai
    //===================================================
    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<User>().Property(x => x.GoogleSubject).HasMaxLength(255);
        modelBuilder.Entity<User>().HasIndex(x => x.GoogleSubject).IsUnique().HasFilter("[GoogleSubject] IS NOT NULL");
        modelBuilder.Entity<Skill>().HasIndex(x => x.NormalizedName).IsUnique();
        modelBuilder.Entity<JobSkill>(entity =>
        {
            entity.HasKey(x => new { x.JobId, x.SkillId });
            entity.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Skill>().WithMany().HasForeignKey(x => x.SkillId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.SkillId, x.JobId });
        });
        modelBuilder.Entity<CandidateSkill>(entity =>
        {
            entity.HasKey(x => new { x.UserId, x.SkillId });
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Skill>().WithMany().HasForeignKey(x => x.SkillId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.SkillId, x.UserId });
        });
        modelBuilder.Entity<AIAnalysisResult>(entity =>
        {
            entity.HasOne<JobApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.ApplicationId, x.CreatedAt });
            entity.Property(x => x.Score).HasPrecision(5, 2);
            entity.ToTable(t => { t.HasCheckConstraint("CK_AIAnalysisResults_Score", "[Score] BETWEEN 0 AND 100"); t.HasCheckConstraint("CK_AIAnalysisResults_Json", "ISJSON([ResultJson]) = 1"); });
        });
        modelBuilder.Entity<ResumeAnalysisResult>(entity =>
        {
            entity.HasOne<Resume>().WithMany().HasForeignKey(x => x.ResumeId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.ResumeId, x.CreatedAt });
            entity.Property(x => x.Score).HasPrecision(5, 2);
            entity.ToTable(t => { t.HasCheckConstraint("CK_ResumeAnalysisResults_Score", "[Score] BETWEEN 0 AND 100"); t.HasCheckConstraint("CK_ResumeAnalysisResults_Json", "ISJSON([ResultJson]) = 1"); });
        });
        modelBuilder.Entity<ApplicationStatusHistory>(entity =>
        {
            entity.HasOne<JobApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.ChangedByUserId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.ApplicationId, x.ChangedAt });
        });
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => new { x.ActorUserId, x.CreatedAt });
        });
        modelBuilder.Entity<Job>().HasIndex(x => new { x.CompanyId, x.CreatedAt });
        modelBuilder.Entity<Job>().HasIndex(x => new { x.IsActive, x.LastDateToApply });
        modelBuilder.Entity<JobApplication>().HasIndex(x => new { x.JobId, x.Status, x.AppliedAt });
        modelBuilder.Entity<Interview>().HasIndex(x => new { x.ApplicationId, x.ScheduledAt });
        modelBuilder.Entity<Message>().HasIndex(x => new { x.ConversationId, x.CreatedAt });
        // =================================================
        // User Email Unique
        // =================================================
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();
        // =================================================
        // User - Company
        // One User has One Company
        // =================================================
        modelBuilder.Entity<Company>()
            .HasOne(c => c.User)
            .WithOne(u => u.Company)
            .HasForeignKey<Company>(c => c.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        // =================================================
        // Company - Jobs
        // One Company has Many Jobs
        // =================================================
        modelBuilder.Entity<Job>()
            .HasOne(j => j.Company)
            .WithMany(c => c.Jobs)
            .HasForeignKey(j => j.CompanyId)
            .OnDelete(DeleteBehavior.Cascade);
        // =================================================
        // Job Salary Precision
        // =================================================
        modelBuilder.Entity<Job>()
            .Property(j => j.Salary)
            .HasPrecision(18, 2);
        // =================================================
        // User - Resume
        // One User has Many Resume records
        // =================================================
        modelBuilder.Entity<Resume>()
            .HasOne(r => r.User)
            .WithMany(u => u.Resumes)
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        // =================================================
        // User - Job Applications
        // One User has Many Applications
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .HasOne(a => a.User)
            .WithMany(u => u.Applications)
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        // =================================================
        // Job - Applications
        // One Job has Many Applications
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .HasOne(a => a.Job)
            .WithMany(j => j.Applications)
            .HasForeignKey(a => a.JobId)
            .OnDelete(DeleteBehavior.Cascade);
        // =====================================================
        // Interview - Job Application
        // One Application can have Many Interviews
        // NoAction avoids SQL Server multiple cascade
        // path problems through User / Job.
        // =====================================================
        modelBuilder.Entity<Interview>()
            .HasOne(i => i.Application)
            .WithMany()
            .HasForeignKey(i => i.ApplicationId)
            .OnDelete(DeleteBehavior.NoAction);
        // =================================================
        // Resume - Job Applications
        //
        // NoAction avoids SQL Server multiple cascade
        // path problems.
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .HasOne(a => a.Resume)
            .WithMany()
            .HasForeignKey(a => a.ResumeId)
            .OnDelete(DeleteBehavior.NoAction);
        // =================================================
        // Job Application - Unique Application
        // One Candidate can apply only once for the same Job
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .HasIndex(a => new
            {
                a.UserId,
                a.JobId
            })
            .IsUnique();
        // =================================================
        // Job Application - Name
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.Name)
            .IsRequired()
            .HasMaxLength(150);
        // =================================================
        // Job Application - Email
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.Email)
            .IsRequired()
            .HasMaxLength(200);
        // =================================================
        // Job Application - Contact
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.Contact)
            .IsRequired()
            .HasMaxLength(20);
        // =================================================
        // Job Application - Qualification
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.Qualification)
            .IsRequired()
            .HasMaxLength(150);
        // =================================================
        // Job Application - Course
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.Course)
            .IsRequired()
            .HasMaxLength(150);
        // =================================================
        // Job Application - College Name
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.CollegeName)
            .IsRequired()
            .HasMaxLength(200);
        // =================================================
        // Job Application - Skills
        // Stored as comma-separated string
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.Skills)
            .IsRequired()
            .HasMaxLength(1000);
        // =================================================
        // Job Application - Experience
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.Experience)
            .IsRequired();
        // =================================================
        // Job Application - Status
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.Status)
            .IsRequired()
            .HasMaxLength(50);
        // =================================================
        // Job Application - ATS Score
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.ATSScore)
            .IsRequired();
        // =================================================
        // Job Application - Applied At
        // =================================================
        modelBuilder.Entity<JobApplication>()
            .Property(a => a.AppliedAt)
            .IsRequired();
        // =================================================
        // Notification - User
        // =================================================
        modelBuilder.Entity<Notification>()
            .HasOne(notification => notification.User)
            .WithMany(user => user.Notifications)
            .HasForeignKey(notification => notification.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        // =================================================
        // Notification - Job
        // =================================================
        modelBuilder.Entity<Notification>()
            .HasOne(notification => notification.Job)
            .WithMany()
            .HasForeignKey(notification => notification.JobId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Notification>()
            .HasIndex(x => new 
            { 
                x.UserId, 
                x.IsArchived, 
                x.CreatedAt 
            }); 
        modelBuilder.Entity<Notification>()
            .HasIndex(x => new 
            { 
                x.UserId, 
                x.IsRead, 
                x.IsArchived, 
                x.CreatedAt 
            });
        // =================================================
        // UserProfile - User
        // One User has One Profile
        // =================================================
        modelBuilder.Entity<UserProfile>()
            .HasOne(profile => profile.User)
            .WithOne(user => user.Profile)
            .HasForeignKey<UserProfile>(profile => profile.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        // =================================================
        // Saved Job - Unique
        // =================================================
        modelBuilder.Entity<SavedJob>()
            .HasIndex(saved => new
            {
                saved.UserId,
                saved.JobId
            })
            .IsUnique();
        // =================================================
        // Saved Job - User
        // =================================================
        modelBuilder.Entity<SavedJob>()
            .HasOne(saved => saved.User)
            .WithMany(user => user.SavedJobs)
            .HasForeignKey(saved => saved.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        // =================================================
        // Saved Job - Job
        // =================================================
        modelBuilder.Entity<SavedJob>()
            .HasOne(saved => saved.Job)
            .WithMany(job => job.SavedByUsers)
            .HasForeignKey(saved => saved.JobId)
            .OnDelete(DeleteBehavior.Cascade);
        // =================================================
        // Refresh Token - Unique Hash
        // =================================================
        modelBuilder.Entity<RefreshToken>()
            .HasIndex(token => token.TokenHash)
            .IsUnique();
        // =================================================
        // Refresh Token - User
        // =================================================
        modelBuilder.Entity<RefreshToken>()
            .HasOne(token => token.User)
            .WithMany(user => user.RefreshTokens)
            .HasForeignKey(token => token.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        // =================================================
        // User Settings
        // =================================================
        modelBuilder.Entity<UserSettings>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasIndex(x => x.UserId)
                .IsUnique();

            entity.HasOne(x => x.User)
                .WithOne()
                .HasForeignKey<UserSettings>(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        // =========================================================
        // CONVERSATION
        // =========================================================
        modelBuilder.Entity<Conversation>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new
            {
                x.CompanyId,
                x.CandidateId,
                x.ApplicationId
            })
            .IsUnique();
            entity.HasOne(x => x.Company)
                .WithMany(x => x.Conversations)
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Candidate)
                .WithMany(x => x.ConversationsAsCandidate)
                .HasForeignKey(x => x.CandidateId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Application)
                .WithOne(x => x.Conversation)
                .HasForeignKey<Conversation>(x => x.ApplicationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.IsArchived)
                .HasDefaultValue(false);
        });
        // =========================================================
        // MESSAGE
        // =========================================================
        modelBuilder.Entity<Message>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Content)
                .IsRequired()
                .HasMaxLength(5000);
            entity.Property(x => x.IsRead)
                .HasDefaultValue(false);
            entity.HasOne(x => x.Conversation)
                .WithMany(x => x.Messages)
                .HasForeignKey(x => x.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Sender)
                .WithMany(x => x.MessagesSent)
                .HasForeignKey(x => x.SenderId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
