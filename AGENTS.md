# WMBank development

## Code readability and developer experience
The learner knows C++ and Python and is new to C# and ASP.NET Core. Write idiomatic, maintainable code an early-career engineer can navigate, modify and confidently explain.
- Make business rules explicit. Use descriptive names and straightforward control flow. Avoid clever syntax, deeply nested expressions and overly condensed code.
- Prefer established framework capabilities. Avoid unnecessary patterns, generic abstractions, reflection, CQRS, MediatR, event sourcing and extra architectural layers.
- Preserve security, correctness, maintainability, functionality and testability. When approaches are equally suitable, choose the most readable one.
- Comment on non-obvious decisions, business rules and security considerations. Skip line-by-line narration.
- Follow the existing plan and three-day deadline. Avoid unnecessary refactoring of completed functionality.

## Teach the reasoning behind the code
Introduce unfamiliar or advanced concepts when they genuinely help WMBank. Explain each in plain language and precise developer terminology. Keep tutorials in docs/learning-log.md and production comments focused.

For each such implementation, use this sequence.
1. Show the simplest intuitive approach a beginner might try.
2. Explain its limitations and what could go wrong with a concrete example.
3. Show how the actual WMBank implementation addresses those limitations.
4. Explain the relevant C# syntax and software engineering principles.
5. Discuss viable alternatives, their consequences and the trade-offs that justify the choice for WMBank.

When application review is implemented, compare `application.Status = "Approved";` with a validated decision. Explain how an enum names valid states, why the server must separately check the current state, officer authorization and mandatory KYC verification, and why history records the actor, reason and time.

## Milestone learning requirements
Distinguish four study priorities in every entry. Identify essential business logic to understand, C# and .NET concepts to learn, framework boilerplate to recognize and advanced details to study later. Compare naive and professional implementations where useful. If a milestone has no business logic, say so and identify the essential system behavior.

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
