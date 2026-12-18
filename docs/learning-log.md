# WMBank learning log

## Milestone 1 foundation

**Study goal** — Explain how the API can be alive while PostgreSQL is unavailable.

### Files and responsibilities

| File | What it does |
| --- | --- |
| [WMBank.slnx](../WMBank.slnx) | Groups the API and test projects for solution-wide builds and tests. |
| [dev.ps1](../dev.ps1) and [Compose](../docker-compose.yml) | Load local settings and run PostgreSQL with a persistent volume. The script creates an ignored .env on first use. |
| [Database.cs](../backend/WMBank.Api/Configuration/Database.cs) | Uses the configured Default connection string or builds one from local environment settings. |
| [ApplicationUser.cs](../backend/WMBank.Api/Models/ApplicationUser.cs) | Gives WMBank its own user type with inherited Identity fields. |
| [InitialIdentity migration](../backend/WMBank.Api/Data/Migrations/20261218060918_InitialIdentity.cs) | Defines schema changes in Up and their reversal in Down. |
| [vite.config.ts](../frontend/vite.config.ts) | Proxies requests starting with /api to port 5080 during development. |

### Five sections to study in order

1. [App.tsx](../frontend/src/App.tsx) — Follow `useEffect` into `probe`. Find why a failed fetch leaves the database status unknown.
2. [Program.cs](../backend/WMBank.Api/Program.cs) — Start at `MapGroup`. Compare the two `MapHealthChecks` calls and identify which one skips database checks.
3. [Program.cs](../backend/WMBank.Api/Program.cs) — Trace `AddDbContextCheck` back to `AddDbContext` and `UseNpgsql`. These lines connect the probe to PostgreSQL.
4. [ApplicationDbContext.cs](../backend/WMBank.Api/Data/ApplicationDbContext.cs) — Follow the base class to understand why an empty class body still produces seven Identity tables.
5. [HealthTests.cs](../tests/WMBank.Tests/HealthTests.cs) — Find the connection string override in the constructor. Predict each assertion before reading it.

### Follow a request

Click **Check again**. React updates the attempt counter and runs both probes concurrently. Follow `GET /api/health/ready` from the browser on port 5173.

1. Vite forwards the relative path to ASP.NET Core on port 5080.
2. Routing selects the readiness endpoint. Both probes share a limit of 120 requests per minute. If exhausted, the limiter returns 429 before the check runs.
3. The health endpoint runs the registered EF check. Dependency injection supplies an ApplicationDbContext, and EF calls `CanConnectAsync` through Npgsql.
4. A successful check returns HTTP 200 with `Healthy`. A failed database check returns 503 with `Unhealthy`. Vite relays the response to React.
5. React displays **Connected** or **Unavailable**. If the API cannot be reached, React displays **Unknown** for PostgreSQL because it has no evidence about the database.

The sibling request to `/live` skips every registered check. Both endpoints use ASP.NET Core health middleware directly. No controller action runs here.

### C# through familiar languages

- `var builder = ...` works like C++ `auto`. The compiler infers a fixed type. Python names can later bind to objects of unrelated types.
- `_ => false` is a lambda like Python's `lambda _: False`. The health check predicate ignores its argument and excludes every check.
- `ApplicationDbContext(... options) : IdentityDbContext<ApplicationUser>(options)` uses a C# primary constructor. Like C++ base initialization or Python's `super().__init__(options)`, it passes configuration to the parent. Angle brackets select the user type, similar to a C++ template argument.
- `AddDbContext` registers a scoped dependency. Think of a FastAPI session dependency supplied through `Depends`. ASP.NET Core creates the context when requested within a scope and disposes it when the scope ends.
- `public partial class Program { }` exposes the compiler-generated entry point to `WebApplicationFactory<Program>`. The factory hosts the app for tests, much like FastAPI's TestClient.

### Why these choices matter

- **Separation of concerns** keeps connection settings in Database.cs and service registration in Program.cs. Tests can substitute a connection string without editing the application.
- **Keep it simple** means using the framework's built-in EF health check. A repository layer would add code without changing the connectivity question.
- **Failure isolation** lets operators distinguish a running API from an unavailable dependency. The response exposes only a status. A successful connection alone cannot prove that migrations are current.

### Two exercises

1. With both servers running, open browser developer tools, select Network and click **Check again** once. Find the live and ready requests. Expect both URLs to use port 5173 and both response bodies to read `Healthy` when PostgreSQL is reachable. Explain why the browser never calls port 5080 directly.
2. From the repository root, run `dotnet test --filter FullyQualifiedName~ReadinessFailsSafelyWithoutPostgres` while Compose is healthy. Expect one passing test. Locate the port in HealthTests.cs that makes the test independent of your running database.

### Five interview questions

1. **Why separate liveness from readiness?** A database outage can block work while the API process remains responsive. Restarting the API may accomplish nothing.
2. **Why does ApplicationDbContext have no explicit user tables?** Its IdentityDbContext base class supplies the model and mappings.
3. **What is the difference between creating and applying a migration?** The first generates C# schema changes. The second executes pending changes against the selected database.
4. **Why use a Vite proxy?** The browser sends same-origin requests to Vite, which forwards API calls internally. React can keep relative URLs.
5. **What does the outage test prove?** The hosted API returns 503 and a generic body for an unreachable database. A separate readiness request through Vite verifies successful access to the real development database.
