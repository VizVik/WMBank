# Progress
## Milestone 1 · 2026-12-18
- Created .NET 10 solution, Identity context and migration, Compose PostgreSQL 17, Vite React status page and integration tests.
- InitialIdentity applied and replayed. Verified seven Identity tables and migration history.
- Solution build passed, three xUnit tests passed, frontend lint and production build passed. NuGet audit passed after updating Identity to 10.0.16. npm reported zero vulnerabilities.
- Direct OpenAPI and readiness requests returned 200. Vite served the page and proxied live and ready with Healthy responses. Verified over HTTP, without a visual browser check.
- Next up are HTTPS development, authentication, role provisioning and customer profiles. No cloud resources deployed.

## Milestone 2 · 2026-12-18
- Reviewed and applied CustomerProfiles. Added atomic Customer registration, role initialization, development staff provisioning, cookie sign-in/out, session restoration, antiforgery validation, lockout, rate limiting and customer-only profile reads and updates.
- React now serves /login, /register, /customer, /customer/profile, /officer, /support and /status. Role-specific workspaces are shells.
- Solution build passed with zero warnings and errors. All 11 tests passed, including the original three health tests. Authentication tests used an isolated PostgreSQL database. Frontend lint and production build passed.
- Headless Edge verified Vite probes, registration, login, refresh, saved city after reload, mobile profile width, role redirects, both demo staff sign-ins and logout on an isolated database. The first attempt reached Vite before API readiness. Waiting for readiness resolved it.
- Loopback HTTP is development-only. Production HTTPS setup, proxy trust, durable keys, MFA, email verification and recovery remain deferred. See [learning notes](learning-log.md#milestone-2-authentication-and-profiles). Next up are banking products and application management.

## Milestone 3 · 2026-12-19
- Confirmed the two existing demo role memberships. Old failure codes were discarded, so the historical cause remains unknown. Development now reports safe Identity codes. Isolated tests verified invalid password diagnostics, repeat provisioning and refusal to promote a customer.
- Applied 20261219050425_BankingWorkflow. Five new tables, three seeded products, private synthetic KYC, shared officer review, correction and resubmission, concurrency protection, status history and a scoped inbox. No pending EF model changes.
- Solution build passed with zero warnings and errors. All 19 xUnit tests passed, including all 11 earlier tests. Frontend lint, TypeScript and Vite build passed. Automated tests used temporary PostgreSQL databases and private storage.
- Edge through Vite verified registration, profile completion, two savings drafts with synthetic proofs, submission, officer filtering and review, attachment download, verification and approval, separate rejection, customer timelines, both notices, mark-all-read and support route redirection. Corrections and credit card and loan workflows were exercised through HTTP integration tests.
- Development startup without demo variables passed with Healthy live and ready checks and HTTP 200 OpenAPI. No temporary databases remained. Verification APIs stopped. See [learning notes](learning-log.md#milestone-3-banking-workflow) and README limitations.
- Next is customer support ticket management, followed by WM Assist and AWS work.

## Milestone 4 · 2026-12-19
- Customer ticket list, creation, optional owned application link, replies and reopening. Agents can search, filter, claim, update priority and status, reply and resolve. Scope is limited to unclaimed and self-assigned tickets.
- Applied UpdateProductCopy and SupportAndAnalysis after migration review. The portal no longer shows assessment wording. Keep using synthetic data only.
- Verified customer registration, banking approval and rejection regression paths, linked ticket creation, claim, customer-visible edited response and resolution through Edge and Vite. Ownership and concurrent version protections are exercised in integration tests. [Learning entry](learning-log.md#milestone-4-customer-support).

## Milestone 5 · 2026-12-19
- Comprehend and Bedrock adapters compiled. Local Mock is explicit. Assistance includes tone, summary, editable draft, actions, selected policies and provider metadata. Added bounded context, output validation, partial results, audit metadata and stale-draft protection.
- Solution build passed with zero warnings and errors. 41 xUnit cases passed, none skipped, including 19 previous cases and 12 synthetic evaluation cases. Frontend lint, TypeScript and Vite build passed. Edge verified the four outputs, mock labelling, final-state grounding, no automatic message, insertion, editing and sending. Isolated tests verified manual replies under partial and total provider failure.
- No live AWS requests, subscriptions or provisioning. Next is approved AWS account and IAM setup, live inference verification, S3, optional SNS, EC2 deployment, security review and submission. [Learning entry](learning-log.md#milestone-5-hybrid-agent-assistance).
