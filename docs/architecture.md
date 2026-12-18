# Architecture
One ASP.NET Core process hosts a controller-based modular monolith. AuthController delegates to Identity and CustomerRegistration. ProfileController restricts access by Customer role and authenticated user ID. The profile shares its key with AspNetUsers. IdentitySetup initializes roles and optional Development staff.

```mermaid
flowchart LR
  Browser[React in browser] -->|relative /api| Vite[Vite dev proxy]
  Vite --> API[ASP.NET Core]
  API -->|cookie and CSRF| Controllers[Auth and profile]
  Controllers --> Identity
  Controllers --> EF
  API -->|readiness| EF[ApplicationDbContext]
  Identity[Identity stores] --> EF
  EF -->|Npgsql| DB[(PostgreSQL 17)]
```

Dependency injection constructs a scoped DbContext per request. It inherits IdentityDbContext to supply the user and role schema. Migrations run explicitly. Liveness skips dependencies. Readiness uses EF CanConnectAsync and returns only a status. It does not validate schema currency.

React restores the session via GET /api/auth/me. Each write obtains a fresh request token from GET /api/auth/csrf. MVC checks it against the antiforgery cookie and principal. The three React shells contain no privileged data. Protect each future staff API separately.

Use same-origin HTTPS in deployment. Configure allowed hosts, trusted proxy handling, database TLS and external secrets before deployment. The local Compose account initializes the cluster and is unsuitable for production. Probes share a fixed-window limit per process. Credential endpoints share a per-IP limit. Vite presents a single loopback IP. Future private storage and AI providers sit behind injected interfaces.
