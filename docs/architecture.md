# Architecture
One ASP.NET Core process hosts a controller-based modular monolith. The only current HTTP features are health probes and development OpenAPI. Controllers and services for business features will arrive with their use cases.

```mermaid
flowchart LR
  Browser[React in browser] -->|relative /api| Vite[Vite dev proxy]
  Vite --> API[ASP.NET Core]
  API -->|readiness| EF[ApplicationDbContext]
  Identity[Identity stores] --> EF
  EF -->|Npgsql| DB[(PostgreSQL 17)]
```

Dependency injection constructs a scoped DbContext per request. It inherits IdentityDbContext to supply the user and role schema. Migrations run explicitly. Liveness skips dependencies. Readiness uses EF CanConnectAsync and returns only a status. It does not validate schema currency.

Use same-origin HTTPS in deployment. Configure allowed hosts, trusted proxy handling, database TLS and external secrets before deployment. The local Compose account initializes the cluster and is unsuitable for production. Probes share a fixed-window limit per process. Add targeted limits, role and resource policies, antiforgery token delivery and secure local HTTPS before sign-in. Future private storage and AI providers sit behind injected interfaces.
