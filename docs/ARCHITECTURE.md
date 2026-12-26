# Architecture

## Request flow

React pages call the shared API services. The ASP.NET controllers validate authorization and delegate to domain services. Services use repositories backed by Entity Framework Core and SQL Server. This separation should remain the default for new features: controller -> service -> repository.

## Authentication

- Registration accepts only supported roles; admin creation must never be exposed publicly.
- Login returns a short-lived JWT access token and sets a rotating refresh token as an HttpOnly cookie.
- The frontend keeps the access token in `sessionStorage`; shared API code retries once after a 401 using the refresh cookie.
- Production must use HTTPS, strict allowed origins, strong externally supplied JWT keys, and secure cookie settings.

## Recruitment intelligence

ATS/job matching is deterministic: required skills and resume evidence produce an explainable score. Candidate-facing suggestions should identify missing evidence, structure, and role-specific terms without inventing experience. Optional LLM analysis is recruiter-facing decision support and must remain separate from automated status changes.

### AI-Hire Match Intelligence Agent

`MatchIntelligenceAgent` orchestrates the recruiter-side analysis. It calculates a deterministic weighted score from required skills, experience, project evidence, education, preferred skills, certifications, resume structure, and job-description relevance. Gemini is used only for contextual research, summaries, suggestions, and interview focus.

The agent returns evidence for each scoring criterion, missing mandatory requirements, and a human-review checklist. It never calls an application-status API: `AutoShortlistingPerformed` is always false and `FinalDecisionRequiresHuman` is always true. Recruiters and HR remain responsible for shortlisting, rejection, interview, and hiring decisions.

### AI-Hire Resume Coach Agent

`ResumeCoachAgent` orchestrates candidate-side resume analysis through `POST /api/Resume/{resumeId}/coach`. It combines the existing resume analysis service with a deterministic 100-point readiness model: contact details (5), summary (10), skills (20), experience (20), achievements (15), education (10), projects (10), certifications (5), and ATS-readable structure (5).

The response includes a readiness band, per-section score, evidence, improvement guidance, and ordered priorities. Suggestions are truth-first: the agent may recommend clearer wording or stronger evidence, but must never fabricate employment, education, projects, skills, or metrics.

## Main domains

- Identity: user, roles, refresh tokens
- Candidate: profile, resume, saved jobs, applications
- Employer: company, jobs, pipeline
- Collaboration: messages, notifications, interviews
- Intelligence: skill extraction, ATS scoring, job matching, AI summaries
- Governance: admin approval and reports
