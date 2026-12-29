# AI-Hire Recruitment Platform

AI-Hire is a full-stack recruitment workspace for candidates, employers, and platform administrators. It combines job discovery and applicant tracking with deterministic ATS matching and optional Gemini-assisted recruiter insights.

## Product capabilities

- Candidate: profile, job discovery, saved jobs, applications, resume upload, ATS analysis, interview tracking, messaging, and notifications.
- Employer: company profile, job publishing, applicant pipeline, explainable candidate analysis, interview scheduling, and messaging.
- Admin: company approval, user/job oversight, dashboards, and recruitment reports.
- AI boundary: ATS scores are deterministic and explainable. Gemini produces recruiter-facing summaries and suggestions; it does not make hiring decisions or replace the ATS score.
- Match Intelligence Agent: compares the immutable application resume with weighted job requirements, maps evidence, identifies gaps, and prepares an HR review checklist. It cannot shortlist or reject candidates.
- Resume Coach Agent: scores candidate resume readiness across contact details, summary, skills, experience, achievements, education, projects, certifications, and ATS-readable structure, then returns evidence-backed improvement priorities without inventing experience.

## Technology

- Frontend: React 19, Vite, React Router, Axios, Lucide icons
- Backend: ASP.NET Core 10 Web API, Entity Framework Core, SQL Server, JWT authentication
- Resume processing: PDF/DOCX parsing, skill extraction, ATS scoring, optional Gemini analysis

## Local setup

Prerequisites: Node.js 20+, .NET 10 SDK, and SQL Server/LocalDB.

1. Set development secrets. Never commit these values:

   ```powershell
   cd Backend/Backend
   dotnet user-secrets set "Jwt:Key" "use-a-long-random-secret-of-at-least-32-characters"
   dotnet user-secrets set "GEMINI_API_KEY" "your-key-if-ai-analysis-is-needed"
   ```

2. Update `Backend/Backend/appsettings.json` if your SQL Server connection differs from the default.
3. Restore and prepare the database:

   ```powershell
   dotnet restore Backend/Backend/Backend.csproj
   dotnet ef database update --project Backend/Backend/Backend.csproj
   npm.cmd install --prefix frontend
   ```

4. Run `start-app.cmd`, or start both services manually:

   ```powershell
   dotnet run --project Backend/Backend/Backend.csproj --launch-profile https
   npm.cmd run dev --prefix frontend
   ```

5. Open `http://localhost:5173`. Swagger is available from the backend development URL shown in its terminal.

## Functional test flow

1. Register a company and a candidate with different email addresses.
2. Sign in as the configured development admin and approve the company.
3. As the company, complete the company profile and publish a job with explicit required skills.
4. As the candidate, upload a PDF/DOCX resume, run Resume Coach, review its section scores and improvement priorities, find the job, save it, and apply.
5. As the company, open the applicant pipeline, review the transparent match result, optionally run AI analysis, update status, and schedule an interview.
6. As the candidate, verify application status, notification, interview, and messaging flows.

## Quality checks

```powershell
npm.cmd run build --prefix frontend
npm.cmd run lint --prefix frontend
dotnet build Backend/Backend.slnx
```

The current application builds successfully. The repository still contains legacy ESLint debt in older dashboard/message components; see `docs/PRODUCTION-ROADMAP.md` for the prioritized hardening backlog.

## Security and responsible AI

- Refresh tokens use HttpOnly cookies; access tokens remain session-scoped.
- Configure HTTPS in production and provide secrets through environment configuration or a secret manager.
- Resume/ATS output should be treated as decision support. Do not automatically reject candidates from an AI-generated result.
- Define job-related criteria, show score reasons, retain human review, and provide a route for candidates to correct inaccurate data.

## Production deployment

Build the combined ASP.NET Core and React release from the repository root:

```powershell
dotnet publish Backend/Backend/Backend.csproj -c Release -o ./publish
```

The publish target installs the locked frontend dependencies and includes the compiled React app in `wwwroot`. Serve the published application over one HTTPS origin, so `/api` and client-side routes work without the Vite development proxy. Node.js is required on the build machine, but the published app runs with the .NET 10 runtime.

Set these environment variables or equivalent host settings before starting the service:

- `ASPNETCORE_ENVIRONMENT=Production`
- `ConnectionStrings__DefaultConnection` to the production SQL Server database connection string.
- `Jwt__Key` to a unique, randomly generated signing secret of at least 32 bytes.
- `GeminiSettings__ApiKey` to the production AI service secret if AI analysis is enabled.
- `AllowedHosts` to the public hostname.

Apply EF Core migrations to the production database before starting the app. Provision the administrator through the deployment's trusted database administration process. Configure the HTTPS certificate or hosting reverse proxy, and preserve the runtime upload directories (`wwwroot/resumes`, `wwwroot/application-resumes`, `wwwroot/profile-images`) on durable storage. Back up the database and uploads together. Local test uploads are excluded from publish output.

After deployment, verify HTTPS, registration and login, authorized file downloads, recruitment workflows and the admin report PDF using the public hostname.

### Contact enquiries

The public contact form records enquiries in a private Excel workbook, `Backend/Backend/App_Data/ContactQueries.xlsx` in local development. Configure a persistent private path with `Contact__WorkbookPath` on the host. The workbook contains the enquiry reference, submission time, name, email, subject, message and mail delivery status. It is excluded from Git and publishing.

Set `Contact__Recipient`, `Contact__Smtp__Host`, `Contact__Smtp__Port`, `Contact__Smtp__Username` and `Contact__Smtp__Password` using server secrets (or the equivalent colon-separated .NET user secrets locally). Without working SMTP credentials the enquiry remains stored with a pending delivery status; failed deliveries are recorded separately. Never commit the SMTP password.

### Google Sign-In

Create a Web application OAuth client in Google Auth Platform. Add `http://localhost:5174` to Authorized JavaScript origins for local development, and the production HTTPS origin for the deployed application. This integration uses the Google Identity Services JavaScript callback and verifies signed ID tokens on the backend, so no client secret or OAuth redirect URI is required for this flow.

Configure the client ID locally:

```powershell
dotnet user-secrets set --project Backend/Backend/Backend.csproj "Authentication:Google:ClientId" "YOUR_CLIENT_ID.apps.googleusercontent.com"
```

For production use `Authentication__Google__ClientId`. Apply the `AddGoogleAccountLink` migration before deploying. Existing password accounts must confirm their current password when linking for the first time. Company registration remains subject to admin approval; administrators continue using password sign-in.

See [AI-DEMO-SETUP.md](AI-DEMO-SETUP.md) for AI configuration and [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for system boundaries.
