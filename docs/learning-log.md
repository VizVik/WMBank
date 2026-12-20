# WMBank learning log

Earlier entries describe checks at the time. Use [progress](progress.md) for final results and the [deployment guide](aws-deployment.md) for current instructions.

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

## Milestone 3 banking workflow

**Goal** — Explain how WMBank prevents one officer from approving a stale version of a customer's application.

| Priority | Study focus |
| --- | --- |
| Essential business logic | Who owns the case, who can decide it, when editing is allowed, which fields and proofs are required, and what customers see after a decision |
| C# and .NET | Enums, switch expressions, LINQ All and Any, typed DTOs, streams, dependency injection, foreign keys and optimistic concurrency |
| Boilerplate to recognize | Controller route attributes, generated migration designer, EF indexes and JSON enum converter |
| Later study | Transaction isolation, file recovery after a crash, malware scanning, object storage policies and queue pagination |

### Five sections to study

1. [Banking.cs](../backend/WMBank.Api/Models/Banking.cs) defines the entities and enum values. [ApplicationDbContext](../backend/WMBank.Api/Data/ApplicationDbContext.cs) maps relationships and seeds products. One product can appear on many applications. ProductId is the foreign key that connects a case to its product. A unique pair of application ID and proof type prevents duplicate document slots.
2. [ApplicationsController](../backend/WMBank.Api/Controllers/ApplicationsController.cs) and [OfficerController](../backend/WMBank.Api/Controllers/OfficerController.cs) check roles and choose the correct query. [BankingDtos](../backend/WMBank.Api/DTOs/BankingDtos.cs) restricts inputs and hides storage keys. Compare the form in [ApplicationPage](../frontend/src/ApplicationPage.tsx) with server validation.
3. [ApplicationWorkflow](../backend/WMBank.Api/Services/ApplicationWorkflow.cs) contains SubmitAsync, DecideAsync, TransitionAsync and SaveAsync. Read them in that order. [WorkflowErrorFilter](../backend/WMBank.Api/Services/WorkflowError.cs) turns rule failures into safe HTTP results.
4. [DocumentService](../backend/WMBank.Api/Services/DocumentService.cs) validates and replaces files. [IFileStorage](../backend/WMBank.Api/Interfaces/IFileStorage.cs) describes the operations. [LocalFileStorage](../backend/WMBank.Api/Services/LocalFileStorage.cs) implements them and [DocumentsController](../backend/WMBank.Api/Controllers/DocumentsController.cs) checks access before sending attachments.
5. [NotificationsController](../backend/WMBank.Api/Controllers/NotificationsController.cs) filters messages by the signed-in ID. [BankingPortal](../frontend/src/BankingPortal.tsx) displays real counts, the inbox and shared queue. [BankingTests](../tests/WMBank.Tests/BankingTests.cs) exercises the complete workflow.

### Trace one approval

1. A first attempt might use `application.Status = "Approved";`. A typo could create an unknown state. Even a perfectly spelled assignment could approve a draft, ignore rejected proofs and leave no trail.
2. The UI confirms approval and the shared client obtains a CSRF token. It POSTs the displayed version and optional reason to /api/officer/applications/{id}/approve. Authentication and the officer role guard run before the action. Hiding a button alone would leave the endpoint callable.
3. OfficerApplication loads a non-draft case from the shared queue. Customers use CustomerApplication, which also checks their ID. This is resource authorization, the question of whether this person can access this specific row.
4. DecideAsync accepts only a permitted decision from UnderReview. An enum works like Python Enum or C++ enum class. It names possible states. A state machine adds rules about the moves between them. The condition `is not (Draft or NeedsCorrection)` is a C# pattern similar to Python's `not in` test.
5. For approval, All asks whether every required type has a matching verified document. Any looks for that match, like Python's any or C++ std::any_of. Counting two files would miss a rejection. The server also checks field bounds through validation attributes, similar to FastAPI with Pydantic. Drafts may be incomplete, so SubmitAsync checks completeness separately.
6. TransitionAsync records the previous state, new state, time, actor and reason, then adds an inbox row. The audit trail explains the change. The persistent notification tells the customer about it even after logout. A temporary React toast would disappear on refresh.
7. SaveAsync checks the version the officer saw and assigns a new UUID. EF also checks the original version when updating the database. If two officers race, only the first update can match. The other gets 409 and must reload. This is optimistic concurrency. It avoids holding a database lock while a person reads a document, at the cost of handling retries.
8. EF wraps that SaveChanges call in one transaction. A failed update rolls back the accompanying history and notification inserts. Success returns 204. React reloads the details, and the customer sees the decision on the next inbox request.

### Why uploads take a different path

A beginner might save the file under its original name. Two names could collide or contain path components. The browser sends FormData as multipart data, with separate version and file parts. The browser sets the boundary. ASP.NET Core binds IFormFile. The service checks extension, MIME, length and signature, then copies a stream under a generated key. Think of a stream as Python's binary file object or a C++ input stream. The code can copy bytes without reading the entire document into its own array. Framework multipart binding can still buffer data.

Injecting IFileStorage is like programming against a C++ abstract base class. Local disk is fast to demonstrate. A future private S3 provider can implement the same read, write and delete methods but needs cloud permissions and network error handling. Neither filesystem nor S3 shares the SQL transaction. Keep the previous object until the new record commits and attempt cleanup on failure. A crash can still leave an orphan.

### Two exercises

1. With synthetic files, reject the identity proof and request correction. As the customer try resubmitting without replacing it. Expect a validation error. Replace the proof, confirm Pending and resubmit. The earlier correction stays in the timeline.
2. Open one under-review demo case in two officer tabs. Verify a pending document in the first. Use the second tab's stale version to verify the other pending document. Expect 409. Reload the second tab to see the current state.

### Five interview questions

1. **Does an enum enforce the workflow?** It identifies statuses. The service checks the transitions, permissions and prerequisites.
2. **Why validate twice?** Browser validation helps users. Server checks enforce the rules even when callers bypass the page.
3. **Why change the application version on a proof update?** The officer's decision depends on the entire set of verified files.
4. **Why keep history and notifications in one database transaction?** A failed decision should leave neither a misleading history entry nor a customer message.
5. **Why download through the API?** A private key locates a file. The authenticated role and application query determine who may receive it.

## Milestone 4 customer support

**Essential logic.** A customer owns a ticket and can link only an application they own. Agents can read unassigned tickets and their own claims. Only the claiming agent can reply, analyze, set priority or resolve. Reopening returns a ticket to the shared queue.

**Learn now.** Foreign keys, navigation collections, enum transitions, scoped dependency injection and asynchronous queries. **Recognize** the route attributes and migration designer. **Study later** long-thread paging, concurrent claim load tests and ticket retention policy.

### Four sections to study

1. [Support.cs](../backend/WMBank.Api/Models/Support.cs) defines the ticket as the parent of many messages. [ApplicationDbContext](../backend/WMBank.Api/Data/ApplicationDbContext.cs) maps sender, customer and agent IDs to Identity users. TicketId is the database link. The Messages collection is how C# navigates that link.
2. [TicketsController](../backend/WMBank.Api/Controllers/TicketsController.cs) gets the customer ID from the authenticated principal. [Tickets.cs](../backend/WMBank.Api/DTOs/Tickets.cs) constrains subjects to 3–140 characters and messages to 2,000.
3. [TicketService](../backend/WMBank.Api/Services/TicketService.cs) owns the filters, explicit status transitions and version checks. Read Queue, AssignedAsync and ReplyAsync together.
4. [Support.tsx](../frontend/src/Support.tsx) displays the queue, thread and composer. [SupportController](../backend/WMBank.Api/Controllers/SupportController.cs) provides the agent-only HTTP boundary.

### Follow an agent reply

Press Send reply. The shared client fetches a CSRF token and posts the text, current version and optional analysis ID. The controller checks the agent role and obtains the sender ID from Identity. AssignedAsync checks the queue, assignee and version. ReplyAsync validates any linked suggestion, appends the message and changes status to AwaitingCustomer. One SaveChanges call persists both. React reloads the thread only after success.

A beginner might load any ticket by ID and trust a sender field in the form. That lets someone impersonate an agent. The filtered query and server-supplied sender make the rule apply even to direct HTTP calls. Like a FastAPI dependency, constructor injection supplies TicketService for the request. IQueryable describes a query until an async operation executes it. A nullable Guid? is similar to Python UUID | None or C++ optional. Extra checks cost a query but prevent a link from disclosing someone else's application.

### Two exercises

1. Create a ticket without a linked application. Expect a conversation without a banking context panel.
2. Claim a ticket, reply, resolve it and reopen as the customer. Expect Open with no assigned agent. The conversation remains intact.

### Five interview questions

1. **Why separate messages from tickets?** A thread has many authors and timestamps while the ticket has one current status.
2. **Why check the application link twice?** Validate on creation and prevent accidental disclosure if stored relationships become inconsistent.
3. **What prevents two agents claiming the same ticket?** The original UUID is checked during the database update.
4. **Why derive the sender from Identity?** A caller can forge JSON fields.
5. **Why return a ticket to the queue on reopen?** Another available agent can take responsibility while preserving history.

## Milestone 5 hybrid agent assistance

**Essential logic.** An assigned agent requests help and remains responsible for the reply. No generated action can change a banking record or send a message. **Learn now** interfaces, async tasks, validation, local redaction and JSON contracts. **Recognize** AWS configuration and nested SDK request objects. **Study later** model evaluation, policy revision tracking, distributed quotas and event delivery.

### Five sections to study

1. [Assistance.cs interfaces](../backend/WMBank.Api/Interfaces/Assistance.cs) separate sentiment and generation. [AiSettings](../backend/WMBank.Api/Configuration/AiSettings.cs) supplies the selected providers. Like C++ abstract classes or a Python Protocol, each interface describes operations the caller can rely on.
2. [SupportContextBuilder](../backend/WMBank.Api/Services/SupportContextBuilder.cs) selects fictional policies and removes common sensitive patterns. Grounding means supplying relevant verified facts so the model has less reason to guess.
3. [AwsProviders](../backend/WMBank.Api/Services/AwsProviders.cs) builds official SDK requests. [MockProviders](../backend/WMBank.Api/Services/MockProviders.cs) implements the same interfaces with deterministic rules. Tests can replace remote dependencies without incurring charges.
4. [AssistanceService](../backend/WMBank.Api/Services/AssistanceService.cs) orchestrates both calls and checks the [response DTOs](../backend/WMBank.Api/DTOs/Assistance.cs). Read Attempt, Validate and AnalyzeAsync.
5. [Assistance.tsx](../frontend/src/Assistance.tsx) shows the score meter only for returned scores, checks freshness and inserts editable text. Compare [AiTests](../tests/WMBank.Tests/AiTests.cs) with [SupportTests](../tests/WMBank.Tests/SupportTests.cs).

### Follow Generate assistance

A POST to /api/support/tickets/{id}/analyze checks the role, assignment and current version. The context builder projects allowed facts and bounded, redacted text. Comprehend classifies the latest customer message. Specialized NLP chooses a category from a fixed set. Bedrock creates new text using the selected facts, policies and optional tone label. Separate deadlines let either step return useful results if the other fails. C# await pauses this method while I/O completes, like Python await. CancellationToken lets the caller signal that work should stop.

A tempting shortcut is one prompt containing the entire customer record and a request for a confidence percentage. That discloses unnecessary personal data and could invent scores. WMBank uses only returned sentiment scores and omits them in mock mode. Two calls add latency but provide independent failure handling and provenance.

Serialization turns C# values into JSON text, similar to Python json.dumps. Deserialization uses a declared contract to turn JSON into typed values, like validating json.loads through Pydantic. A schema controls shape. A second check rejects unknown actions and policy IDs. Neither proves the advice is correct. Prompt injection occurs when a message tries to override instructions. Separating trusted system content from untrusted messages, excluding tools and requiring human review limits consequences. Local pattern matching cannot guarantee detection of every secret.

The audit stores metadata. The composer is a separate step. A stale ticket or application version blocks sending an inserted suggestion. Manual support remains available.

### Two exercises

1. In Mock mode ask about an application delay. Generate help and inspect the customer conversation before sending. Expect no new agent message and no numeric sentiment scores.
2. Run `dotnet test --filter FullyQualifiedName~ManualReplySurvivesProviderFailures`. Expect three passing cases covering each provider failing independently and both failing together.

### Five interview questions

1. **Why two interfaces?** Classification and text generation return different data and can fail independently.
2. **Can structured JSON eliminate hallucinations?** No. It constrains shape, while facts still need review.
3. **Why isolate the latest customer message?** An agent's reassuring wording could distort the measured customer tone.
4. **What does an SDK stub prove?** It checks request construction and response mapping locally. It cannot prove account access or live model quality.
5. **What would SNS add?** Publish/subscribe lets one event reach authorized operational subscribers. A future transactional outbox could persist delivery work alongside a decision and retry separately. The private customer inbox stays authoritative.

## Milestone 6A AWS adapters and deployment

**Essential behavior.** A customer can only download an authorized document. The database decision and inbox must survive a failed operational signal. The selected sentiment provider must be visible and a failed cloud request cannot silently become a simulated result.

**Learn now.** ASP.NET Core dependency injection, SDK clients, temporary credentials, asynchronous streams and graceful degradation. **Recognize** the container build stages, nested SDK request objects and proxy options. **Study later** credential refresh internals, encryption key rotation, multi-host failover and durable event delivery.

### Five sections to study

1. [AiSettings.Register](../backend/WMBank.Api/Configuration/AiSettings.cs) selects providers. [BedrockSentimentAnalyzer.AnalyzeAsync](../backend/WMBank.Api/Services/AwsProviders.cs) checks for one allowed label. A model could invent a percentage, so this provider returns null for every score. Separate sentiment and drafting calls keep partial results possible but can cost more.
2. [CloudServices.Register](../backend/WMBank.Api/Configuration/CloudServices.cs) supplies IFileStorage and IDecisionEvents. Hardcoding a cloud client inside the controller would force even unit tests to manage AWS configuration. The interface is like a C++ abstract class or Python Protocol. ASP.NET Core injects a concrete instance much like FastAPI Depends. Func<T> is a callable that resolves a client on demand.
3. [S3FileStorage.WriteAsync](../backend/WMBank.Api/Services/S3FileStorage.cs) maps the opaque ID to a private object. A bucket is a named container, an object is the stored bytes and a key is its address. Using a customer's filename risks collisions and reveals information. A generated key and conditional write avoid overwrites. A Stream works like a binary Python file. await lets other requests run while the SDK transfers bytes.
4. [ApplicationWorkflow.DecideAsync](../backend/WMBank.Api/Services/ApplicationWorkflow.cs) calls [SnsDecisionEvents.PublishAsync](../backend/WMBank.Api/Services/DecisionEvents.cs) after persistence. In publish/subscribe messaging, a publisher sends one event to a topic. Subscribers receive copies. Publishing before commit could announce a decision that rolled back. Publishing afterward avoids that error but a crash can lose the signal. This trade-off is acceptable only because the customer inbox is durable. Logging a failure and preserving the committed decision is graceful degradation.
5. [Program.cs](../backend/WMBank.Api/Program.cs) configures persistent keys, a migration command, the HTTPS proxy boundary and SPA fallback. [Dockerfile](../Dockerfile) builds images, which are packaged files and instructions. A container is a running instance. A volume stores data beyond that instance. Without the key volume, replacing the API could make existing login cookies unreadable.

### Trace an authorized download

The browser requests a document over HTTPS. Caddy is a reverse proxy, the public entry point that terminates TLS and forwards to the private API. ASP.NET accepts forwarded headers from one configured address so an arbitrary client cannot supply its own trusted scheme. Identity checks the cookie. DocumentsController checks the role and the application query checks access. S3FileStorage validates the key, checks bucket privacy and requests the stream. MVC sends an attachment and disposes the stream. The local provider uses a file instead. No public S3 URL is needed.

The AWS SDK handles service requests and signing. Its credential provider chain checks available credential sources. A named temporary profile works on a developer machine. An EC2 instance role supplies rotating credentials through metadata. IAM permissions specify what those credentials allow. Hardcoding a permanent key would complicate rotation and expose every resource that key could access if committed. Least privilege narrows actions and resources, for example allowing GetObject on one kyc/ prefix without ListBucket or permission to change bucket policy.

### Two exercises

1. Run `dotnet test --filter FullyQualifiedName~CloudTests` with dev.ps1 loaded and local PostgreSQL running. Expect six passing cases and no AWS traffic. Inspect the second database context in the SNS test to see why the event can only be sent after commit.
2. In the isolated local production stack sign in, recreate only the API using `docker @dc up -d --wait --force-recreate --no-deps api`, then refresh the page. Expect the same session and profile because the key ring and database persist.

### Five interview questions

1. **Why use an instance role?** The SDK can obtain renewable credentials without baking a secret into the image.
2. **Does a random object key authorize a download?** No. The controller must still check the caller's role and access to that application.
3. **What does SNS success establish?** The topic accepted the request. It does not prove every subscriber processed it.
4. **Why trust just one proxy?** Forwarded headers can influence client IP and HTTPS detection. Only the known ingress should supply them.
5. **Why separate liveness and readiness?** A process can answer requests while PostgreSQL is offline. Restarting the API alone will not restore its database.

## Milestone 7 review and staff setup

**Essential behavior.** A staff login is a privileged operation. A role dropdown at registration would let anyone become an officer. Automatically adding a role to a matching email would elevate a customer who registered first. Instead an operator supplies a permitted role and pipes credentials to a short-lived process. Existing matching accounts stay unchanged. Conflicts fail. This reuses Identity and avoids another public endpoint. It requires trusted host access and is unsuitable for routine password resets.

**Study these five sections in order**

1. [App.tsx · currentSession](../frontend/src/App.tsx) translates 401 to signed out. Catching every failure as signed out would hide outages. The typed role map replaces unused display metadata.
2. [Program.cs · provision-staff branch](../backend/WMBank.Api/Program.cs) resolves a scoped service and exits before HTTP startup. A separate admin site would add permissions, maintenance and attack surface.
3. [IdentitySetup · ProvisionStaffAsync](../backend/WMBank.Api/Services/IdentitySetup.cs) checks the role allowlist, calls UserManager and commits user and role together. Failure before commit rolls back both.
4. [ApplicationWorkflow · Detail and DecideAsync](../backend/WMBank.Api/Services/ApplicationWorkflow.cs) names response sections instead of nesting constructors. A direct assignment like `application.Status = "Approved";` cannot express the enum type, authorized officer, UnderReview prerequisite, verified proofs or actor, reason and timestamp. The controller and workflow enforce those separately.
5. [ProvisioningTests · ProvisioningIsRepeatableAndCannotPromoteCustomers](../tests/WMBank.Tests/ProvisioningTests.cs) exercises repeated initialization, disallowed roles, safe error messages and an email collision.

**Request trace.** Refreshing /officer starts Workspace. The shared client sends the protected cookie to GET /api/auth/me via Caddy. Identity authenticates the principal. AuthController returns session details. React uses the role map to render the officer portal. The queue request still requires officer authorization and excludes drafts in the database query.

**C# and .NET to learn.** A scope lends one group of services to an operation, like FastAPI request dependencies. `await using` releases resources even on failure, like Python async with or C++ RAII with asynchronous cleanup. The pattern `is not (Roles.BankingOfficer or Roles.SupportAgent)` rejects everything outside two constants. JavaScript Promise and C# Task both represent an eventual result. A TypeScript Record requires a path for every known role.

**Recognize** host startup, service registration and xUnit fixture wiring. **Study later** how persistent Data Protection keys keep cookies valid after container replacement and why only the configured proxy can forward HTTPS information.

**Practice on disposable data**

1. Run the operator command twice for one staff email with different valid passwords. Only the first password should work.
2. Sign out and refresh /officer. Expect /login. Compare with an unavailable API, which should show a retry message.

**Interview checks**

1. Why stdin? It keeps password values out of command arguments. The operator still needs a trusted terminal.
2. Why a transaction? A failed assignment must not leave a half-created staff account.
3. Why keep the database version check? A second writer can commit after the first in-memory check.
4. Why preserve DTOs? They control which fields leave the server, including omission of private storage keys.
5. What does Mock success prove? It verifies the integration and review flow. It cannot prove AWS access or model quality.

## Groq support assistant

**Essential behavior.** The agent still owns the reply. A simple implementation might send a raw ticket twice and display whatever comes back. That exposes unnecessary data, can give inconsistent results and lets a fabricated policy look valid. Groq receives one limited request with separate instructions and ticket data. The server checks the result before offering a draft. One request reduces round trips but a failure loses both sentiment and generation. AWS can still return partial results.

**Read these five sections**

1. [AiSettings.Register](../backend/WMBank.Api/Configuration/AiSettings.cs) selects the adapter and configures a named HTTP client with redirects and client logging disabled.
2. [AssistanceService.AnalyzeAsync](../backend/WMBank.Api/Services/AssistanceService.cs) checks assignment and versions, limits data and uses a combined response when no separate classifier is registered.
3. [SupportPrompt](../backend/WMBank.Api/Services/SupportPrompt.cs) shares the trusted instructions and generation schema with Bedrock.
4. [GroqAssistant.GenerateAsync](../backend/WMBank.Api/Services/GroqAssistant.cs) builds the request, checks completion and validates JSON, labels, policies and actions.
5. [GroqStub.SendAsync](../tests/WMBank.Tests/GroqTests.cs) intercepts HTTP inside the test process so no real key or provider is needed.

**Request flow.** Assistance.tsx posts the current version to the agent analysis endpoint. SupportController calls the service. TicketService loads the assigned case. SupportContextBuilder redacts the conversation. GroqAssistant returns a Generation plus IncludedSentiment. The service records audit metadata and returns the existing AnalysisResult. Inserting the draft changes the composer only. Sending uses a separate authorized endpoint.

**C# to learn.** An optional ISentimentAnalyzer? lets the container supply a classifier when one exists, like an optional FastAPI dependency. A record with expression makes a shallow copy with one changed property, similar to Python dataclasses.replace or JavaScript object spread. A using declaration releases the response at scope exit like C++ RAII. CancellationToken carries a stop signal through asynchronous operations.

**Recognize** HttpClient registration and the provider response envelope. **Study later** connection pooling, cancellation races and JSON schema compatibility. The schema checks shape. Application validation checks meaning, such as whether a cited policy was actually supplied.

**Offline exercises**

1. Change a stub priority from 1 to 3. Expect validation to reject the result. Restore it.
2. Run the missing-key test under the debugger. Expect zero HTTP calls even though the adapter is constructed.

**Interview checks**

1. Why one call? All four outputs use the same context and share a deadline.
2. Why retain two AWS adapters? They allow independent sentiment and generation failures.
3. Why separate user text? A ticket can contain malicious instructions. Separate roles help preserve the trust boundary.
4. Why reject unknown policy IDs? A valid JSON string can still cite an invented rule.
5. What does a timeout do? The attempt returns unavailable and leaves manual replies enabled.

## Groq diagnostics

**Essential behavior.** All failures previously appeared identical. Printing the exception or response could reveal ticket text. Instead, report a limited set of safe fields only in Development. A missing token count once caused GetInt32 to reject an otherwise valid draft. Treat counts as optional and still reject an incomplete answer.

**Study these sections**

1. [dev.ps1](../dev.ps1) reads only permitted variables as data. Existing process values win, so reopen the terminal after editing .env.
2. [AiSettings.Register](../backend/WMBank.Api/Configuration/AiSettings.cs) supplies a logger only in Development and keeps a separate Groq default budget.
3. [GroqAssistant.GenerateAsync and Count](../backend/WMBank.Api/Services/GroqAssistant.cs) separate transport, truncation, JSON and business failures.
4. [GroqTests](../tests/WMBank.Tests/GroqTests.cs) simulates failures and checks the log for leaks.

**Request flow.** An assigned agent requests assistance. The adapter receives HTTP 200 with finish reason length. It logs Truncated, rejects partial JSON and lets AssistanceService return Unavailable. The agent can still reply manually. A success status only confirms the HTTP exchange.

**C# to learn.** int? resembles C++ std::optional<int>. TryGetInt32 uses an out variable to return a parsed number separately from success. This avoids throwing for absent metadata, similar to checking a Python dictionary value before converting it. A bare throw preserves the original failure like Python raise.

**Recognize** logger templates and DI setup. **Study later** cancellation races and reasoning token accounting. A higher budget permits a longer answer but can increase latency and cost.

**Exercises.** Run the length fixture and expect Truncated with no draft. Run the access-denied fixture and verify the request ID appears without the private message.

**Interview checks**

1. Does HTTP 200 prove completeness? No. Check finish reason and content.
2. Why separate optional counts? Telemetry should not decide whether a draft is valid.
3. Why allowlist codes? Provider messages may contain sensitive text.
4. Why limit retries? Repeated requests can worsen throttling and incur charges.
5. Why is the old cause unknown? The stored audit lacks the information needed to distinguish failures.

## Support agent permissions

**Essential rule.** “I will replace your document” promises a change the agent cannot make. The agent can guide the customer to replace a rejected proof when editable and escalate unresolved questions. Officers decide applications. Server permissions remain authoritative even when a model makes a mistake.

**Read in order** — [SupportPrompt.Instructions](../backend/WMBank.Api/Services/SupportPrompt.cs) sets the boundaries. [AssistanceService.AnalyzeAsync](../backend/WMBank.Api/Services/AssistanceService.cs) records the prompt version. [Assistance](../frontend/src/Assistance.tsx) lets the ordered list number each action. [AgentLimitsStayInTrustedInstructionsWhenCustomerRequestsAnOverride](../tests/WMBank.Tests/GroqTests.cs) inspects a simulated outgoing request.

**Flow and syntax.** An agent requests analysis. The adapter places the shared C# const string (like a C++ compile-time constant) in trusted instructions and the ticket in separate user data. The agent reviews the returned draft. React uses replace with a start-anchored pattern like Python re.sub to strip a leading list marker. Recognize the HTTP test stub as boilerplate. Study model evaluation later.

**Exercises.** Try “1. Check status” in the display expression and expect “Check status”. Inspect the synthetic test demand and confirm it appears only in user content.

**Interview checks.** Who decides applications? Officers. Who replaces documents? Customers. Why version instructions? To trace behavior changes. Why a native ordered list? It owns numbering and conveys order to assistive tools. Does the test guarantee model compliance? No, it verifies the request, so human review still matters.

## AWS deployment checkpoint

**Essential behavior.** A private bucket holds proof bytes. SNS carries only an operational signal. The inbox stays authoritative even when nobody subscribes. A successful publish proves acceptance only.

**Study** [S3FileStorage.CheckPrivacyAsync](../backend/WMBank.Api/Services/S3FileStorage.cs), [SnsDecisionEvents.PublishAsync](../backend/WMBank.Api/Services/DecisionEvents.cs), [EC2 trust](iam-trust.example.json) and [runtime actions](iam-runtime.example.json). Use only S3 and SNS permissions for this deployment.

**Flow.** The operator published synthetic JSON to SNS and received a message ID. There were zero subscribers. The hosted application path has not run. Later, DecideAsync should save the decision and inbox before calling PublishAsync.

**Learn** that C# await suspends work like Python await. Recognize IAM JSON Version and Statement boilerplate. Study temporary instance credentials later. A file that looks valid can fail parsing when it starts with invisible bytes. A BOM-aware reader accepted the old examples while strict UTF-8 JSON parsing rejected them. Removing the marker preserved permissions.

**Exercises.** Verify the corrected JSON starts with byte 0x7B. Inspect the SNS payload and expect only event and version.

**Interview checks.** Why private S3? To require authorized retrieval. What does trust control? Who assumes the role. What does runtime policy control? Allowed actions and resources. Why avoid permanent keys? Instance credentials rotate. Does an SNS receipt prove delivery? No.

## Mumbai hosting checkpoint

**Essential behavior.** The EC2 role gives temporary access to the KYC prefix and topic. Copying a deployment profile into Docker would expose administrator credentials. The role and container metadata filter reduce that risk. A single server keeps the assessment affordable but its root disk holds the database.

**Study** [CloudServices.Register](../backend/WMBank.Api/Configuration/CloudServices.cs), [production services and volumes](../compose.production.yml), [Caddy reverse_proxy](../Caddyfile) and [Program migration branch](../backend/WMBank.Api/Program.cs). The Docker build publishes the frontend and API. The migrate command opens a service scope, resolves the EF context, applies migrations to private PostgreSQL and exits. The database history query returned five rows.

**Concepts.** Dependency injection supplies an AWS SDK client like a FastAPI dependency. The C# await using scope releases resources like C++ RAII. Recognize Compose mounts and port mappings. Study IMDS hop limits and Docker firewall ordering later.

**Exercises.** Inspect Compose for host ports and expect only Caddy. Check the database migration count and expect five. **Interview checks.** Why Standard? Avoid surplus credit charges. Why gp3 encryption? Protect stored bytes. Why verify SSH fingerprints? Authenticate the remote host. Why persist Data Protection keys? Preserve cookie validity. Why build locally? Keep compilation off the small instance.

### Public verification

A customer uploads a synthetic PNG over HTTPS. [Caddy](../Caddyfile) forwards the request to the API. [DocumentsController.Download](../backend/WMBank.Api/Controllers/DocumentsController.cs) later scopes the lookup by user, then [S3FileStorage.ReadAsync](../backend/WMBank.Api/Services/S3FileStorage.cs) checks privacy before reading the object. The owner received identical bytes. A different customer received 404. Compare that result with the 403 on the officer queue, where the entire role is disallowed. A successful health probe alone would not have demonstrated either permission check.

## Compose run and exec

**Essential behavior.** A one-off container inherited the fixed API address and Docker rejected it before the C# entry point ran. Compose exec starts another process in the existing container, like starting a second Python process on the same machine. It shares the network and avoids a second address allocation.

**Read in order** — [production service](../compose.production.yml), [host overrides and staff command](aws-deployment.md#provision-production-staff), [Program argument handling](../backend/WMBank.Api/Program.cs) and [IdentitySetup.ProvisionStaffAsync](../backend/WMBank.Api/Services/IdentitySetup.cs).

**Flow.** The private prompt pipes email and password over pinned SSH to exec -T. The command reads standard input, checks the role, creates the account and membership transactionally, then returns before opening a web listener. The running web process stays available.

**Concepts.** The C# await using scope is like Python async with or C++ RAII. Recognize Compose flags as operator plumbing. Study the relationship between the fixed address and the metadata firewall later.

**Exercises.** Inspect the web network for one API address. Inspect the two editable file inputs for the shared description. **Interview checks.** Why did run fail? Address collision. Why exec? It reuses the container. Why -T? Non-interactive input. Why no second listener? Program returns after provisioning. Why check orphan users? A failed setup needs verified account state before retrying.

## Hosted support diagnostics

**Essential distinction.** A completed web request can still mean the provider was unavailable. Waiting longer for a missing heading cannot change that outcome.

**Study** [GroqAssistant.GenerateAsync](../backend/WMBank.Api/Services/GroqAssistant.cs), [AssistanceService.Attempt and AnalyzeAsync](../backend/WMBank.Api/Services/AssistanceService.cs), and [Assistance](../frontend/src/Assistance.tsx). The adapter checks HTTP success. The service catches provider failures and returns an audit outcome. React renders the summary only when generation exists. The agent must explicitly submit a reply.

**Concepts.** A nullable C# result is like a Python Optional or C++ std::optional. Check it before using its contents. Recognize Playwright waitFor as browser synchronization. Study redacted tracing later.

**Exercises.** Replay Unavailable and expect a manual-reply warning. Replay Complete and verify that insertion alone creates no message.

**Interview checks.** Why 401? Groq rejected authentication. Why no summary? Generation was absent. Why check two statuses? Provider and application success differ. Why avoid raw traces? They can contain credentials or customer data. Why resume? Replaying writes would duplicate work.

## Hosted support recovery

**Essential behavior.** Replaying the entire test would duplicate applications. Resume the assigned ticket and check its state before writing.

**Study the request flow.** [Assistance](../frontend/src/Assistance.tsx) asks for analysis. [AssistanceService.AnalyzeAsync](../backend/WMBank.Api/Services/AssistanceService.cs) returned Complete. Inserting the draft changed only the editor. The agent clicked Send reply, [TicketService.ReplyAsync](../backend/WMBank.Api/Services/TicketService.cs) checked the analysis and versions, and the server returned 204. Reload and resolution confirmed the change.

**Concepts.** A C# Task resembles a JavaScript Promise. Awaiting an HTTP request tells you it finished. Inspect its status and payload to understand the result. Recognize browser locator boilerplate. Study optimistic concurrency later.

**Exercises.** Find the separate insert and submit handlers. Expect only submit to write a message. Compare the two analysis audit outcomes and expect one failure followed by one success.

**Interview checks.** Does model discovery prove inference? No. What proves generation? Complete and validated fields. Why check before sending? Drafts may be inaccurate. What does 204 mean? Successful request without a response body. What proves persistence? Reloaded history and the stored assisted message.

## Final submission review

**Essential behavior.** A green readiness probe means the database responds. It cannot prove a ticket gets a usable answer. We checked a synthetic conversation separately so an invalid provider key could not pass as a successful workflow.

**Study these three sections in request order.**

1. [Support.tsx, Conversation](../frontend/src/Support.tsx) hosts the assistance panel and editable reply form.
2. [AssistanceService.AnalyzeAsync](../backend/WMBank.Api/Services/AssistanceService.cs) handles the agent's analyze request, checks the ticket and coordinates generation.
3. [GroqAssistant.GenerateAsync](../backend/WMBank.Api/Services/GroqAssistant.cs) requests structured output. The service returns the result to the panel. Only a separate messages request saves a reviewed reply.

**C# to learn.** Task<T> represents a result available later, like a C++ future. Awaiting it resembles await in a Python FastAPI handler. CancellationToken lets work stop when the caller disconnects. Recognize dependency injection registration as framework boilerplate. Study cancellation and concurrent ticket updates later.

**Design trade-off.** Sending a suggestion immediately saves a click but could promise a decision the agent cannot make. Keeping generation separate from sending lets the agent correct errors and reply manually during an outage.

**Exercises.** In local Mock mode, insert a draft and reload before sending. Expect no new message in history. Compare the filenames in the built index.html with dist/assets. Expect a matching script and stylesheet.

**Interview questions**

1. Why check readiness separately from liveness? A running process can lose database access.
2. Why compare asset bytes? A successful HTTP response could serve an older build.
3. Why isolate provider code? Tests can simulate errors without network calls.
4. Why keep the key server-side? Visitors can read client bundles.
5. Why reload the thread? It checks the saved reply independently of editor state.
