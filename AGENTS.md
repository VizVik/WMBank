# WMBank development

## Learning after every milestone
Append a milestone entry to docs/learning-log.md before reporting completion. Preserve earlier entries and link the new entry in the handoff. Keep it concise for the three-day deadline and teach from actual WMBank code. Include all seven items.
1. Important files and their responsibilities.
2. Three to five code sections to study, with file links and symbols.
3. One implemented request traced from caller to response.
4. Unfamiliar C# syntax and .NET concepts compared with Python, FastAPI and C++.
5. Engineering principles and architectural decisions tied to concrete examples.
6. Two small practical exercises with expected results.
7. Five technical interview questions with concise answers.

## Workflow and engineering
- Read PROJECT_CONTEXT.md and docs/progress.md first. Update both after each milestone with verified results, limitations and next steps. Stay within the requested milestone. Explain unfamiliar .NET concepts briefly.
- Use ASP.NET Core 10 controllers, EF Core/Npgsql, PostgreSQL Compose, Identity, React TypeScript/Vite, React Router and Tailwind. Verify package compatibility before installation.
- Keep one modular monolith. Use thin controllers, typed DTOs, explicit service rules, dependency injection and async I/O. Use PascalCase for C# public members and React components, camelCase for locals and hooks. Avoid generic repositories and speculative layers.
- Enforce role and resource authorization server-side. Public signup creates Customers only. Use secure HttpOnly cookies, antiforgery, same-origin requests, HTTPS in deployment, rate limits and safe ProblemDetails. Keep secrets outside Git and credentials outside browser storage.
- Validate upload size, type and signature. Use private generated keys outside web root. Never log PII or documents or send them to AI. Separate ticket input from instructions, validate AI output and require human review. Use synthetic data only.
- Run solution build, xUnit tests, frontend lint/build and proxy readiness checks. Add integration and negative authorization tests as features land. Review migrations and staged files. Never push or provision paid AWS resources without approval.
