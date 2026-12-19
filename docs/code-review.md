# Milestone 7 review

Scope covers handwritten API startup, configuration, controllers, models, DTOs, EF mappings, services and interfaces, React pages, helpers, styles, package manifests and deployment files. Generated migrations and lockfiles are reference material. Preserve prior uncommitted 6A work when comparing with HEAD.

## Applied changes

| File and symbol | Finding and action | Regression risk and check |
| --- | --- | --- |
| frontend/src/App.tsx · Workspace | Two session checks handled 401 independently. currentSession returns null only for 401. A successful retry clears the error. homeByRole drops unused titles and labels. | Low. Check refresh, sign-out and three role redirects. |
| backend/WMBank.Api/Services/ApplicationWorkflow.cs · Detail and SubmitAsync | Nested constructors with a, p and c obscured field order. Name each response section and the product completeness flag. Keep projection after authorization and history sorted. | Low. Inspect details, proofs and timeline for both roles. |
| backend/WMBank.Api/Program.cs and Services/IdentitySetup.cs · ProvisionStaffAsync | An empty production installation lacked an operator path for staff. Share Identity creation with Development, allow only two roles, accept piped credentials and exit. | Privileged operation. Check both roles, invalid role, repeated setup and collision with a customer. Restrict Docker access. |

No compelling unused package or speculative layer surfaced in manual review. Short LINQ predicates, product switches, local form guards and comments about trust boundaries have specific purposes. Client hints and server checks serve different audiences.

## Defer for approval

| Location | Proposed change and reason | Risk |
| --- | --- | --- |
| frontend/src/ApplicationPage.tsx and Support.tsx | Split editing and queue state only if they grow. Forms currently share refresh and pending state. | Medium. Remounting can lose unsaved input or stale checks. |
| Services/ApplicationWorkflow.cs · Load and TicketService.ListAsync | Measure collection joins and list size before introducing projections or pagination. | High. Query consistency, API contracts and authorization filters need new tests. |
| Services/DocumentService.cs · UploadAsync and DecisionEvents.cs | Consider durable cleanup and event retries if required. A crash can orphan a key or lose optional SNS delivery. | High. Requires reconciliation, idempotency and potentially schema changes. |

## Keep the necessary complexity

- AuthController and Program enforce Identity, lockout, secure cookies, antiforgery, rate limits and restricted forwarded headers. Removing server checks would let direct HTTP requests bypass React.
- ApplicationWorkflow.DecideAsync and SaveAsync retain role-scoped loading, transition checks, mandatory proofs, version checks and atomic history and inbox writes. A stale tab must never overwrite another decision.
- TicketService.ReplyAsync and AssistanceService.AnalyzeAsync keep assignment, version checks, minimized context, output validation and manual send. Provider interfaces isolate SDK calls and support offline tests.
- Dockerfile, compose.production.yml and Caddyfile keep non-root web processes, explicit migrations, isolated networks and persistent database, key, file and certificate volumes. Keep development secrets separate. The database role still owns application objects. Further splitting migration and runtime grants needs deployment testing.
- IAM examples use placeholders. Remove unused permissions and confirm profile, destination models, region and role credentials before any live run. No live permissions or cross-region access inferred. Local file signatures cannot detect malware. Redaction cannot guarantee removal of every identifier. Use synthetic data only.
