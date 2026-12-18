# WMBank learning log

## Milestone 1 foundation

**Study goal** — Explain how the API can be alive while PostgreSQL is unavailable.

### What to prioritize

| Priority | Milestone 1 focus |
| --- | --- |
| Essential business logic | No banking rules yet. Understand when the page can report a database outage and when it must display Unknown. |
| C# and .NET to learn | Trace how dependency injection supplies the database context and how a lambda selects health checks. |
| Framework boilerplate to recognize | Recognize the generated migration designer and model snapshot. Review the migration's Up method for actual schema changes. |
| Advanced details for later | Explore how WebApplicationFactory starts an in-memory test server and how EF compares model snapshots when generating migrations. |

### Why two health endpoints?

1. **First idea.** A single endpoint such as `app.MapGet("/api/health", () => "Healthy");` answers whenever the API can handle the request. The empty parentheses mean the function takes no arguments.
2. **Failure case.** Stop PostgreSQL and that endpoint still says Healthy. The page could incorrectly tell a customer that the service can save data.
3. **WMBank's approach.** Liveness asks whether the API responds. Readiness asks whether it can also connect to PostgreSQL. During a database outage the API can return 200 for liveness and 503 for readiness.
4. **How it works.** A predicate is a yes-or-no function. In `Predicate = _ => false`, the function ignores each registered check and excludes it from liveness. Readiness uses the default selection of all checks. This separates process health from dependency health.
5. **Trade-off.** A single database-backed endpoint would save one request, but a failure would give the page less information about which component was reachable. Two small requests let the page report each component separately. Readiness checks connectivity only. A missing table could still break a later query.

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

1. [StatusPage.tsx](../frontend/src/StatusPage.tsx) — Follow `useEffect` into `probe`. Find why a failed fetch leaves the database status unknown. This page moved from App.tsx in Milestone 2.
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

## Milestone 2 authentication and profiles

**Goal** — Explain why a signed-in officer gets 403 for a customer profile, and why a customer cannot choose which profile to update.

| Study priority | What to focus on |
| --- | --- |
| Essential logic | Public registration always assigns Customer. Account, role and profile succeed together. A customer can only edit their own row. |
| C# and .NET | Records, validation attributes, claims, async methods, scoped dependency injection and database transactions. |
| Boilerplate to recognize | Identity store registration, controller route attributes, migration designer and cookie settings. Understand their purpose before memorizing syntax. |
| Study later | Cookie data protection keys, security stamp revalidation, concurrency between registrations and distributed rate limits. |

### Five places to study

1. [Program.cs](../backend/WMBank.Api/Program.cs) — Follow AddIdentity, AddAntiforgery and the middleware order. [IdentitySetup](../backend/WMBank.Api/Services/IdentitySetup.cs) creates missing [roles](../backend/WMBank.Api/Models/Roles.cs) and refuses to elevate an existing customer when configuring demo staff.
2. [CustomerRegistration.RegisterAsync](../backend/WMBank.Api/Services/CustomerRegistration.cs) — Find the three writes and the single commit. Compare [CustomerProfile](../backend/WMBank.Api/Models/CustomerProfile.cs) with the key mapping in [ApplicationDbContext](../backend/WMBank.Api/Data/ApplicationDbContext.cs).
3. [AuthController](../backend/WMBank.Api/Controllers/AuthController.cs) — Trace Login, Me and Logout. Check the allowed input fields in [AccountDtos.cs](../backend/WMBank.Api/DTOs/AccountDtos.cs).
4. [ProfileController.OwnProfile](../backend/WMBank.Api/Controllers/ProfileController.cs) — Compare the role attribute with the database filter. Each answers a different permission question.
5. [api.ts](../frontend/src/api.ts) — Follow the antiforgery header from [Forms.tsx](../frontend/src/Forms.tsx) to the API. [App.tsx](../frontend/src/App.tsx) restores sessions and selects the matching workspace. [AuthTests.cs](../tests/WMBank.Tests/AuthTests.cs) demonstrates denied requests.

### Follow Save changes

1. ProfileForm builds JSON from editable fields. Empty optional inputs become null. Email is displayed separately.
2. The client fetches GET /api/auth/csrf through Vite. The browser attaches the session cookie. ASP.NET Core issues a request token for this identity.
3. PUT /api/profile carries that token in X-CSRF-TOKEN. Authentication reads the protected cookie and constructs a ClaimsPrincipal, the server's description of the caller. Authorization checks the Customer role. An anonymous user gets 401 and staff get 403.
4. MVC verifies the antiforgery pair and validates ProfileUpdate. Invalid input returns 400 before the action executes. OwnProfile filters by the signed-in ID. EF tracks changes, sets the updated timestamp through the action and saves to PostgreSQL.
5. HTTP 204 means success without a response body. React shows Changes saved. Reloading fetches /api/auth/me and then /api/profile from the server.

### Reasoning behind the implementation

**Identity and passwords.** A first approach might compare a submitted password with a database column. A leaked plaintext column would expose everyone's passwords. UserManager delegates to Identity's password hasher, which stores a salted, computationally expensive one-way hash in AspNetUsers. SignInManager verifies the supplied password and tracks failures. Two equal passwords can have different hashes. Identity adds tables and configuration, but WMBank gets password policies, lockout and verification without maintaining cryptography.

**Authentication and authorization.** A browser flag such as isOfficer can be changed by its owner. Authentication establishes who signed in. Authorization decides what that person may do. AspNetRoles names permissions groups and AspNetUserRoles links users to roles. Identity supplies role claims in the protected session. The React guard guides navigation. The server checks both role and resource ownership. Role changes can take time to reach an existing cookie.

**Cookies and CSRF.** A React variable disappears on reload. Persisting credentials in browser storage exposes them to page scripts. Identity issues an HttpOnly session cookie that the browser sends automatically. That convenience creates a cross-site request forgery risk if another site induces a write. SameSite cookies and MVC's antiforgery check add protection. Fetching a fresh token before each write costs one round trip but avoids reusing an anonymous token after login. Logout clears the browser cookie. It does not immediately invalidate every copied ticket.

**DTOs and validation.** Binding JSON directly to a database entity could give callers a way to change ownership. A DTO is an allowed list of input fields, similar to a FastAPI Pydantic model. A C# record groups those values. Attributes like [Required] supply validation rules and string? permits null. Registration and profile updates reject unexpected fields. Separate request types add a little code and make sensitive fields harder to expose.

**One-to-one relationship and atomicity.** Saving a user first and a profile later could leave a half-created account. CustomerProfiles.UserId is both a primary key and a foreign key to AspNetUsers.Id. It enforces at most one profile per user. Staff need none. The registration transaction ensures a successful customer receives one. Think of await using as Python's async with or C++ RAII. Leaving scope disposes the transaction and uncommitted changes roll back. The transaction holds resources longer but avoids manual cleanup.

**Dependency injection.** Constructing separate contexts inside each class could put Identity writes outside the profile transaction. ASP.NET Core supplies the same scoped context to the service and Identity store, like a shared FastAPI Depends provider. Constructor parameters declare dependencies. Task<T> represents an operation that eventually produces T, like a Python awaitable or a C++ future. Await lets the request yield during database I/O.

### Two exercises

1. Sign in with a synthetic customer and inspect Network while saving a new city. Expect GET /api/auth/csrf followed by PUT /api/profile returning 204. Reload and verify the city persists. Keep token values private.
2. Run `dotnet test --filter FullyQualifiedName~StaffCannotReadOrWriteCustomerProfile` after loading dev.ps1 with PostgreSQL running. Predict the results from the controller attribute. Both staff cases should pass by observing 403 for GET and PUT.

### Five interview questions

1. **Why distinguish 401 and 403?** The first asks for authentication. The second denies a known caller permission.
2. **Why is a role check insufficient?** Two customers share a role. Filtering by the authenticated user ID separates their rows.
3. **Why hash passwords with a salt?** A unique salt makes equal passwords produce different hashes and limits reuse of precomputed guesses.
4. **Why does login change the CSRF token requirement?** The anonymous token belongs to a different principal. The next write needs a token for the signed-in user.
5. **What happens if saving the profile fails?** The transaction never commits. Earlier Identity user and role writes roll back with the profile.
