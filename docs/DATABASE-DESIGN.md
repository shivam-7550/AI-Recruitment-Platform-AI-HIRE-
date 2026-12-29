# AI-Hire database design

## 1. Database and application connection

Use Microsoft SQL Server with Entity Framework Core (EF Core). The React frontend calls the ASP.NET Core API, and the API uses `ApplicationDbContext` to access SQL Server. The browser never connects directly to the database.

```mermaid
flowchart LR
    React[React frontend] -->|HTTPS /api| API[ASP.NET Core API]
    API --> EF[Entity Framework Core]
    EF --> DB[(SQL Server / AIBackend)]
    API --> Files[Private resume storage]
```

The existing project already uses `AIBackend` on the local default SQL Server instance. Existing EF migrations are the authoritative schema for the current application. The proposed extension below is a design specification; it must be implemented with EF migrations and corresponding service changes before use.

## 2. ER diagram

```mermaid
erDiagram
    USERS ||--o| USER_PROFILES : has
    USERS ||--o| USER_SETTINGS : configures
    USERS ||--o| COMPANIES : owns
    USERS ||--o{ REFRESH_TOKENS : authenticates
    USERS ||--o{ NOTIFICATIONS : receives
    USERS ||--o{ RESUMES : uploads
    COMPANIES ||--o{ JOBS : publishes
    USERS ||--o{ SAVED_JOBS : saves
    JOBS ||--o{ SAVED_JOBS : bookmarked
    USERS ||--o{ JOB_APPLICATIONS : submits
    JOBS ||--o{ JOB_APPLICATIONS : receives
    RESUMES o|--o{ JOB_APPLICATIONS : attaches
    JOB_APPLICATIONS ||--o{ INTERVIEWS : schedules
    JOB_APPLICATIONS ||--o| CONVERSATIONS : opens
    USERS ||--o{ CONVERSATIONS : participates
    COMPANIES ||--o{ CONVERSATIONS : participates
    CONVERSATIONS ||--o{ MESSAGES : contains
    USERS ||--o{ MESSAGES : sends
    SKILLS ||--o{ JOB_SKILLS : classifies
    JOBS ||--o{ JOB_SKILLS : requires
    SKILLS ||--o{ CANDIDATE_SKILLS : classifies
    USERS ||--o{ CANDIDATE_SKILLS : possesses
    JOB_APPLICATIONS ||--o{ AI_ANALYSIS_RESULTS : records
    RESUMES ||--o{ RESUME_ANALYSIS_RESULTS : records
    JOB_APPLICATIONS ||--o{ APPLICATION_STATUS_HISTORY : tracks
    USERS o|--o{ AUDIT_LOGS : performs
```

The last seven entities (`Skills`, `JobSkills`, `CandidateSkills`, `AIAnalysisResults`, `ResumeAnalysisResults`, `ApplicationStatusHistory`, and `AuditLogs`) are proposed additions. All other entities exist in the current EF model.

## 3. Existing tables and responsibilities

| Table | Primary key | Important foreign keys | Purpose |
|---|---|---|---|
| Users | Id | — | Identity, unique email, bcrypt password hash, role |
| UserProfiles | Id | UserId (unique) | Candidate profile, preferences and photo metadata |
| UserSettings | Id | UserId (unique) | Notification and privacy preferences |
| Companies | Id | UserId (unique) | Company identity and approval details |
| Jobs | Id | CompanyId | Job requirements, location, salary, vacancies, deadline |
| Resumes | Id | UserId | Extracted text, file reference, skills, ATS score |
| JobApplications | Id | UserId, JobId, ResumeId (nullable) | Application and immutable submitted resume snapshot |
| Interviews | Id | ApplicationId | Scheduled round, meeting, duration and status |
| Conversations | Id | CompanyId, CandidateId, ApplicationId | Application-specific recruiter chat |
| Messages | Id | ConversationId, SenderId | Content, timestamp, read state |
| Notifications | Id | UserId, JobId (nullable) | In-app notifications |
| SavedJobs | Id | UserId, JobId | Candidate bookmarks |
| RefreshTokens | Id | UserId | Hashed refresh token, expiry and revocation |

All existing identifiers use `uniqueidentifier`. Timestamps use UTC `datetime2`. Salary uses `decimal(18,2)`. Preserve existing keys, snapshots, and foreign-key relationships.

## 4. Proposed extension schema

`PK` = primary key, `FK` = foreign key, `UQ` = unique constraint. Columns listed as optional allow NULL. Times are UTC.

### Skills and normalized relationships

| Table | Columns and SQL Server data types | Constraints |
|---|---|---|
| Skills | Id uniqueidentifier, Name nvarchar(150), NormalizedName nvarchar(150), CreatedAt datetime2(3) | PK Id; UQ NormalizedName |
| JobSkills | JobId uniqueidentifier, SkillId uniqueidentifier, IsRequired bit | PK (JobId, SkillId); FK Jobs/Skills |
| CandidateSkills | UserId uniqueidentifier, SkillId uniqueidentifier, Source nvarchar(30), UpdatedAt datetime2(3) | PK (UserId, SkillId); FK Users/Skills |

`Source` distinguishes candidate-entered skills from resume-extracted skills. Normalize whitespace and capitalization consistently; preserve meaningful punctuation such as C# and C++. Required skills win when the same skill appears in both job lists. Application skill snapshots must remain immutable.

### AI analysis history

| Column | AIAnalysisResults | ResumeAnalysisResults |
|---|---|---|
| Id | uniqueidentifier PK | uniqueidentifier PK |
| Parent | ApplicationId uniqueidentifier FK JobApplications | ResumeId uniqueidentifier FK Resumes |
| RequestedByUserId | uniqueidentifier FK Users, optional | uniqueidentifier FK Users, optional |
| AnalysisMode | nvarchar(20) | nvarchar(20) |
| AlgorithmVersion | nvarchar(50) | nvarchar(50) |
| ModelName | nvarchar(100), optional | nvarchar(100), optional |
| Score | decimal(5,2) | decimal(5,2) |
| ResultJson | nvarchar(max) | nvarchar(max) |
| InputHash | char(64) | char(64) |
| CreatedAt | datetime2(3) | datetime2(3) |

Check Score between 0 and 100 and `ISJSON(ResultJson) = 1`. Store the real analysis mode (AI or Local), version, evidence and suggestions. The input hash identifies the exact resume/job or resume version reviewed. Store each successful run separately; retain `JobApplications.JobMatchScore` as the latest displayed score and update it transactionally with the history entry. Resume analysis history is scoped to the candidate and must be removed under its account deletion policy.

### ApplicationStatusHistory

| Column | SQL Server type | Rule |
|---|---|---|
| Id | uniqueidentifier | PK |
| ApplicationId | uniqueidentifier | FK JobApplications |
| PreviousStatus | nvarchar(50) | Optional for initial state |
| NewStatus | nvarchar(50) | Required |
| ChangedByUserId | uniqueidentifier | Optional FK Users |
| Reason | nvarchar(500) | Optional |
| ChangedAt | datetime2(3) | Required, UTC |

Record the initial application, recruiter status changes and interview-driven status changes in the same database transaction as the application update. New history rows describe actual events. For existing applications, record a baseline with an unknown previous status and the actual migration timestamp; do not invent historical dates or transitions.

### AuditLogs

| Column | SQL Server type | Rule |
|---|---|---|
| Id | uniqueidentifier | PK |
| ActorUserId | uniqueidentifier | Optional FK Users, delete set null |
| Action | nvarchar(100) | Required |
| EntityType | nvarchar(80) | Required |
| EntityId | uniqueidentifier | Optional, polymorphic reference |
| Outcome | nvarchar(30) | Required |
| DetailsJson | nvarchar(max) | Optional sanitized metadata |
| CreatedAt | datetime2(3) | Required, UTC |

Record company approvals/rejections, job moderation and security-sensitive account changes. Never include passwords, tokens, credentials, raw resume text, or unnecessary personal data in an audit log. Restrict log access to administrators and configure a retention policy.

## 5. Index and integrity plan

| Table | Index | Purpose |
|---|---|---|
| Users | UNIQUE (Email) | Login; existing |
| Jobs | (CompanyId, CreatedAt DESC) | Recruiter job list |
| Jobs | (IsActive, LastDateToApply) | Active job browsing |
| JobApplications | UNIQUE (UserId, JobId) | Prevent duplicate application; existing |
| JobApplications | (JobId, Status, AppliedAt DESC) | Applicant pipeline |
| Interviews | (ApplicationId, ScheduledAt) | Interview schedule |
| Messages | (ConversationId, CreatedAt) | Ordered chat history |
| Notifications | (UserId, IsRead, IsArchived, CreatedAt) | Existing unread query support |
| Skills | UNIQUE (NormalizedName) | Canonical lookup |
| JobSkills | (SkillId, JobId) | Reverse job skill lookup |
| CandidateSkills | (SkillId, UserId) | Reverse candidate skill lookup |
| AIAnalysisResults | (ApplicationId, CreatedAt DESC) | Analysis history and latest result |
| ResumeAnalysisResults | (ResumeId, CreatedAt DESC) | Resume analysis history |
| ApplicationStatusHistory | (ApplicationId, ChangedAt) | Application timeline |
| AuditLogs | (ActorUserId, CreatedAt DESC) | Admin audit review |

Verify existing indexes before adding duplicates. Preserve SQL Server's current `NoAction` relationships where multiple cascade paths would occur. Explicitly update the existing candidate account deletion transaction to remove new dependent history and skill records, and anonymize retained audit actors according to policy.

## 6. How to connect the current application

1. Open SQL Server Management Studio (SSMS) and connect to the local instance `.` with Windows Authentication. The current local database is `AIBackend`.
2. In PowerShell at the repository root, configure the backend connection through user secrets (Windows Authentication, local development only):

   ```powershell
   dotnet user-secrets set --project Backend/Backend/Backend.csproj "ConnectionStrings:DefaultConnection" "Server=.;Database=AIBackend;Trusted_Connection=True;Encrypt=False;TrustServerCertificate=True;Connect Timeout=10;"
   ```

3. For a new empty development database, change `Database=AIBackend` to a new name such as `AIBackend_Development`. Install the matching EF CLI locally if it is missing:

   ```powershell
   dotnet tool install --global dotnet-ef --version 10.0.10
   dotnet ef database update --project Backend/Backend/Backend.csproj
   ```

   Alternatively, starting the backend in Development applies the existing migrations automatically. The migration command creates the current schema, not the proposed extension.

4. Start the backend and frontend in separate terminals:

   ```powershell
   dotnet run --project Backend/Backend/Backend.csproj --launch-profile https
   npm.cmd run dev --prefix frontend
   ```

5. Open the frontend URL printed by Vite. No React connection string is required. The API proxy forwards requests to the ASP.NET Core backend.

For production use `ConnectionStrings__DefaultConnection` in the server's secret configuration. Use an encrypted SQL connection with certificate verification and a least-privileged database identity. Use a separate migration identity when feasible. Keep JWT and Gemini secrets separate from database credentials.

## 7. Safe migration sequence for the proposed extension

1. Back up the existing database and runtime uploads; restore to a separate development database for rehearsal.
2. Add EF models, Fluent API mappings, and indexes for the seven proposed tables. Generate a new additive EF migration and inspect its SQL. Avoid manually creating matching tables in SSMS, since EF's migration history must remain consistent.
3. Add dual-write logic for new job skills and candidate-entered/extracted skills; backfill existing comma-separated fields with canonical values in batches. Compare results and retain legacy strings until all readers have migrated.
4. Add analysis history persistence, status history writes and audit records. Update account deletion and authorization to cover the new dependent records.
5. Run end-to-end tests for registration, matching, interview status changes, reports, historical data, account deletion, rollback and concurrency. Verify that older records without analysis history remain readable.
6. Generate a reviewed idempotent deployment SQL script after the migration exists:

   ```powershell
   dotnet ef migrations script --idempotent --project Backend/Backend/Backend.csproj --output database-migrations.sql
   ```

7. Apply the reviewed script to the target database and publish the matching backend version. Keep the legacy columns until a later migration proves they are no longer used.

The seven extension tables are now represented by EF Core models and the `ExtendRecruitmentDatabase` migration. The local development launch profiles select `AIHire_Development`. Staging and production require an explicit `ConnectionStrings__DefaultConnection` environment variable to prevent accidental use of the old database. For local staging or production testing, use the corresponding `AIHire_Staging` or `AIHire_Production` database name. The production host must also provide its own JWT key and optional AI key.

The migration creates the schema; application services still need to populate normalized skills, analysis history, status history, and audit logs. Existing application behavior continues to use its established columns until these writers and readers are migrated.
