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

Use same-origin HTTPS in deployment. Configure allowed hosts, trusted proxy handling, database TLS and external secrets before deployment. The local Compose account initializes the cluster and is unsuitable for production. Probes share a fixed-window limit per process. Credential endpoints share a per-IP limit. Vite presents a single loopback IP. Configurable private storage and AI providers sit behind injected interfaces.

## Milestone 3 data model

Migration 20261219050425_BankingWorkflow adds five tables. The migration inserts the three demo products once. PostgreSQL stores required proof types in an integer array and amounts as numeric(14,2). Enum order is persisted, so preserve existing numeric values when extending. Restricted foreign keys protect banking history from cascaded deletes.

```mermaid
erDiagram
  AspNetUsers ||--o| CustomerProfiles : owns
  AspNetUsers ||--o{ AspNetUserRoles : has
  AspNetRoles ||--o{ AspNetUserRoles : grants
  CustomerProfiles ||--o{ Applications : submits
  Products ||--o{ Applications : selects
  AspNetUsers o|--o{ Applications : reviews
  Applications ||--o{ Documents : requires
  AspNetUsers o|--o{ Documents : verifies
  Applications ||--|{ StatusHistory : tracks
  AspNetUsers ||--o{ StatusHistory : changes
  Applications ||--o{ Notifications : generates
  AspNetUsers ||--o{ Notifications : receives
  Products {
    int Id PK
    int ProductType
    bool IsActive
    intArray RequiredDocuments
  }
  Applications {
    uuid Id PK
    string Reference UK
    string CustomerId FK
    int ProductId FK
    string ReviewingOfficerId FK
    int Status
    decimal Amount
    uuid Version
  }
  Documents {
    uuid Id PK
    uuid ApplicationId FK
    int DocumentType
    string StorageKey
    int VerificationStatus
    string VerifiedByUserId FK
  }
  StatusHistory {
    uuid Id PK
    uuid ApplicationId FK
    string ChangedByUserId FK
    int PreviousStatus
    int NewStatus
    datetime ChangedAtUtc
    string Reason
  }
  Notifications {
    uuid Id PK
    string UserId FK
    uuid RelatedApplicationId FK
    datetime ReadAtUtc
  }
```

## Application lifecycle

```mermaid
stateDiagram-v2
  [*] --> Draft
  Draft --> Submitted : Customer submits
  Submitted --> UnderReview : Officer starts
  UnderReview --> NeedsCorrection : Officer gives reason
  NeedsCorrection --> Submitted : Customer resubmits
  UnderReview --> Approved : Officer confirms verified proofs
  UnderReview --> Rejected : Officer gives reason
  Approved --> [*]
  Rejected --> [*]
```

Customers access their own records. All Banking Officers share every non-draft case, including corrections and closed cases, plus current profile details and private downloads. ReviewingOfficerId records the reviewer and grants no exclusive lock. Support Agents have no banking permissions. Officer checks and customer ownership filters run in the API.

The Version UUID changes for every edit, upload, verification and transition. The service compares the submitted version, then EF checks the original version in SQL. A stale write gets 409. One SaveChanges transaction persists the application, related changes, timeline and any notification. The unique (ApplicationId, DocumentType) index limits each required slot to one file. Replacements use new random keys and reset verification. Database and filesystem operations cannot share that transaction. See README for recovery limitations.

## Banking API

All paths below start with /api. All writes use the session cookie and a current X-CSRF-TOKEN. Application writes after creation carry the latest detail version. Reload details after a successful write. Enum names are JSON strings.

| Role | Method and path | Contract |
| --- | --- | --- |
| Customer | GET /products | Active catalog with product type and required proofs |
| Customer | GET or POST /applications | Own summaries or create with productId, returning 201 and id |
| Customer | GET or PUT /applications/{id} | Detail including documents and history, or edit with version and fields |
| Customer | POST /applications/{id}/submit | Submit or resubmit with version |
| Customer | POST /applications/{id}/documents/{type} | Multipart file and version, create or replace IdentityProof or AddressProof |
| Customer or officer | GET /applications/{id}/documents/{documentId} | Authorized attachment download |
| Officer | GET /officer/applications | Shared queue, optional status and reference search query parameters |
| Officer | GET /officer/applications/{id} | Review details, live profile, document metadata and history |
| Officer | POST /officer/applications/{id}/review | Start with version |
| Officer | POST /officer/applications/{id}/approve, /reject or /correction | Append one action to the case URL. Supply version and reason, optional for approval |
| Officer | POST /officer/applications/{id}/documents/{documentId}/verify or /reject | Supply version and optional remarks as reason, required for rejection |
| Customer | GET /notifications or /notifications/unread-count | Own messages or count |
| Customer | POST /notifications/{id}/read or /notifications/read-all | Mark one or all own messages read |

The existing authentication endpoints are GET /auth/csrf, POST /auth/register, POST /auth/login, GET /auth/me and POST /auth/logout. Customers use GET and PUT /profile. Development OpenAPI lists the exact routes.

## Milestones 4 and 5

```mermaid
erDiagram
    AspNetUsers ||--o{ Tickets : opens
    AspNetUsers o|--o{ Tickets : claims
    Applications o|--o{ Tickets : contextualizes
    Tickets ||--|{ TicketMessages : contains
    AspNetUsers ||--o{ TicketMessages : authors
    Tickets ||--o{ Analyses : records
    AspNetUsers ||--o{ Analyses : requests
```

Migration 20261219065330_UpdateProductCopy updates three descriptions. Migration 20261219065542_SupportAndAnalysis adds the above ticket, message and audit tables with restricted foreign keys. Tickets have unique references, an owner, optional bank application and assignee, indexed timestamps and a concurrency UUID. Messages sort by generated sequence. Analyses contain metadata only.

Customers see only their own tickets. Support agents see unassigned tickets and their own claims, including resolved claims. Claiming is self-assignment. A competing agent loses access after the first claim commits. Agents must claim before changing priority, status, replying or analyzing. Officers have no support routes. Customer ownership of linked applications is checked at creation and when projecting the limited product and verification status context.

```mermaid
stateDiagram-v2
  [*] --> Open
  Open --> InProgress : Claim
  InProgress --> AwaitingCustomer : Agent reply or status
  AwaitingCustomer --> InProgress : Customer reply or agent status
  InProgress --> Resolved : Agent
  AwaitingCustomer --> Resolved : Agent
  Resolved --> Open : Customer reopens and clears assignment
```

Follow-ups on unclaimed tickets leave them open. Replies cannot change resolved tickets. Priorities are Low, Normal, High and Urgent. Changes require the displayed version and a valid antiforgery token. A 409 indicates stale state or an invalid transition. Refresh before retrying.

| Base path | Methods and suffixes |
| --- | --- |
| /api/tickets | GET list, POST create with subject, category, body and optional applicationId |
| /api/tickets/{id} | GET detail, POST /messages, POST /reopen |
| /api/support/tickets | GET shared queue filtered by search, status, priority and category |
| /api/support/tickets/{id} | GET detail, POST /assign, /messages, /status, /priority or /analyze |

Send version in each existing-ticket POST. Messages include body and optionally analysisId for an inserted reply. Status and priority requests add the corresponding enum. Analysis requires explicit agent action and returns a proposal. No banking service or message-sending endpoint is exposed to the model. See [AI design](ai-assistant.md).

## SNS and decision consistency

Live delivery is deferred. The optional SNS adapter publishes a fixed application.decision.recorded signal after approval, rejection or a correction request commits. No account identifier, reference, reason or outcome is passed to the publisher. A five-second cancellation budget and up to one SDK retry limit the attempt. Failures produce a generic warning. There is no guaranteed delivery, replay or deduplication. Crashes can lose a signal and retries may duplicate it. The PostgreSQL inbox remains authoritative. For a later deployment, put sanitized event metadata into a transactional outbox alongside the banking decision. A worker can publish after commit to a restricted topic with bounded retries, event IDs and duplicate-tolerant subscribers. Keep customer identifiers, addresses, decision details and files out of shared events. No outbox, AWS topic, subscriptions or external delivery currently exist.

## Milestone 6A runtime

```mermaid
flowchart LR
  Browser -->|HTTPS| Caddy
  Caddy -->|one trusted hop| API[ASP.NET Core and React]
  API -->|private network| PostgreSQL
  API --> Keys[Persistent cookie keys]
  API --> Storage[Local volume or private S3]
  API --> AI[Mock or Bedrock with optional Comprehend]
  API -. after commit .-> SNS[Optional operational topic]
```

The multi-stage Dockerfile publishes a single-origin application. Caddy forwards scheme and client address from a single configured IP. Controllers precede the SPA fallback. Database migrations run as an explicit one-off command. Liveness checks process health. Readiness uses the existing EF probe. Neither probe calls AWS.

Local storage remains default. S3 checks all four bucket-level public access block flags before each read or write, validates the generated GUID, requires a new kyc/ object key on upload, requests SSE-S3 and uses the existing authorized download route. Block Public Access does not prohibit all explicit cross-account grants. Limit bucket policies and enforce private ownership. See [deployment and migration](aws-deployment.md).
