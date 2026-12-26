# Production readiness roadmap

## P0 — before public deployment

- Rotate all historical secrets and use a managed secret store.
- Add backend integration tests for registration, login, token rotation, authorization, job application, and status transitions.
- Add frontend tests for auth, resume upload, apply flow, and role guards.
- Resolve the remaining legacy ESLint errors and enable lint as a required CI check.
- Validate uploads by content signature, scan files, use private object storage, and enforce retention limits.
- Add rate limiting, structured audit events, health checks, centralized error monitoring, and database backups.
- Replace development CORS and database settings with environment-specific configuration.

## P1 — product hardening

- Split large dashboard/message bundles with route-level lazy loading.
- Add email verification, password reset, account lockout, and optional MFA.
- Add pagination and server-side filtering to jobs, applicants, messages, and reports.
- Add an explainability panel showing matched/missing criteria and a candidate correction workflow.
- Add recruiter notes, scorecards, pipeline history, hiring-team permissions, and data export/deletion.

## P2 — scale and intelligence

- Add background queues for resume parsing, notifications, and AI analysis.
- Add semantic matching only after evaluation against a representative, bias-reviewed dataset.
- Add model/version tracking, prompt/result auditability, cost controls, and human override reporting.
- Track time-to-review, stage conversion, candidate response time, and quality-of-hire signals without using protected attributes.
