# Reading WMBank

Follow one request before reading every class. The links below are in study order.

1. **Browser** — [App.tsx](../frontend/src/App.tsx) restores the session and chooses a portal. Forms.tsx handles credentials and profiles. BankingPortal and ApplicationPage manage lists and details. Support and Assistance separate conversation editing from generation. [api.ts](../frontend/src/api.ts) sends same-origin cookies, fetches a fresh antiforgery token before each write and translates validation failures.
2. **Server boundary** — [Program.cs](../backend/WMBank.Api/Program.cs) connects services and request middleware. Configuration selects providers. Controllers enforce roles and get the user ID from Identity. DTOs define accepted fields and response shapes. Models define stored state. Data/ApplicationDbContext maps relationships and version tokens. Services implement rules. Interfaces isolate external operations. Read tests/WMBank.Tests alongside each flow.
3. **Sign in** — AuthController uses Identity. Registration assigns Customer and saves the related profile in a transaction. AspNetUsers holds the password hash. AspNetUserRoles links users to AspNetRoles. Authentication establishes who owns a protected cookie. Authorization decides what that principal may access. The profile shares the user's key. A route guard cannot protect a direct API call. A 401 means sign in, a 403 means insufficient permission and a scoped lookup can hide another user's record with 404.
4. **Submit** — ApplicationPage calls api with the current version. POST /api/applications/{id}/submit reaches ApplicationsController.Submit. [ApplicationWorkflow](../backend/WMBank.Api/Services/ApplicationWorkflow.cs) filters by owner, checks profile, product fields and proofs, then records Submitted, actor, UTC time, reason and notification. EF Core sends changes through Npgsql to PostgreSQL together. The page reloads details. A stale version yields 409. Draft → Submitted → UnderReview → Approved or Rejected. NeedsCorrection returns to Submitted after edits. Approval requires verified mandatory proofs. The shared officer queue excludes drafts.
5. **KYC** — DocumentService.UploadAsync checks editability, size, extension, MIME and signature. IFileStorage writes a private generated key. PostgreSQL holds metadata. Replacement involves two systems, so cleanup can fail. DocumentsController authorizes reads before returning bytes. Inspect VerifyAsync for officer decisions.
6. **Support** — TicketsController scopes customer conversations. SupportController handles the agent queue. [TicketService](../backend/WMBank.Api/Services/TicketService.cs) moves Open to InProgress on claim. Agent replies move to AwaitingCustomer. A customer reply on an assigned case restores InProgress. Resolved tickets must reopen, clearing assignment.
7. **Assistance** — [AssistanceService.AnalyzeAsync](../backend/WMBank.Api/Services/AssistanceService.cs) checks assignment and version. SupportContextBuilder limits and redacts input. Sentiment uses the latest customer text. Generation separates trusted instructions and policies from ticket data. Validate checks lengths, allowed policy IDs and ordered action codes. A timeout can leave partial results. The agent edits and sends explicitly. ReplyAsync checks analysis, ticket and linked application versions.
8. **Deployment** — Configuration/AiSettings.cs selects hosted Groq, local Mock or optional Bedrock generation with Comprehend or Bedrock sentiment. CloudServices.Register selects Local or S3 and optional SNS. SDK clients resolve credentials externally. Dockerfile builds Vite and publishes .NET. Caddy terminates HTTPS for the same-origin SPA and API. Compose keeps PostgreSQL private and persists files, certificates, database and cookie protection keys. Run migrations explicitly before startup. See [runbook](aws-deployment.md).

## Interview priorities

Explain ownership, transition rules, concurrency, private files, permission checks before AI and human approval first. Recognize generated EF snapshots, migration plumbing, lockfiles and Vite scaffolding. Study provider schemas and proxy internals later.

A C# primary constructor such as TicketService(ApplicationDbContext db) asks the container for a database context, like FastAPI Depends. Task<T> resembles a JavaScript Promise or Python awaitable. A C# interface resembles a C++ abstract base with pure virtual methods. LINQ Where looks like Python filtering but EF can translate it to SQL before enumeration. A nullable Guid? models an optional ID like std::optional. An enum limits named choices but the service still decides which transition is legal.

## After submission

Use a branch, disposable data and offline providers. These exercises are pending.

- [ ] Add a product. Trace seeds, required documents and field rules through the UI and tests.
- [ ] Add an optional profile field across model, migration, DTO, form and persistence test.
- [ ] Create a read-only endpoint. Test anonymous, wrong-role and owner access.
- [ ] Change one submission rule. Prove existing drafts still load and invalid submissions fail.
- [ ] Write an xUnit test for two edits with the same version. Expect one conflict.
- [ ] Change a trusted prompt in AwsProviders and inspect the captured SDK request offline.
- [ ] Switch an AWS provider in test configuration with mocked clients. Verify selected sentiment behavior without live calls.
- [ ] Debug a denied request. Inspect status, role and ownership in the debugger without logging cookies or PII.
