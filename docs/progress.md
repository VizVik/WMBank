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
