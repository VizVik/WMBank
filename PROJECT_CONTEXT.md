# WMBank handoff
Three-day pre-joining assessment for a CSE student learning C# and ASP.NET Core. Work at this Git root. Keep explanations practical.

## Assessment and acceptance criteria
Build a secure full-stack .NET Core web application using AWS (assessment allows AWS or Azure). Customers register, create profiles, apply for banking products, upload KYC, track status and receive approval or rejection notifications. An agent assistant must summarize tickets, generate suggested replies, analyze sentiment and prioritize next-best actions with reasons.

- WM Personal covers Customer login and profile, fictional savings accounts, credit cards and personal loans, draft/submission, uploads, timeline, persistent in-app notifications and support conversations. Email is optional.
- WM Operations gives Banking Officers a review queue, authorized document access and verification, decisions and correction requests. Enforce Draft → Submitted → UnderReview → Approved or Rejected. Allow UnderReview → NeedsCorrection → Submitted. Record actor, timestamp and reason. Require all mandatory documents verified before approval.
- WM Assist gives Support Agents a ticket queue, conversation and authorized application context. Use a provider-independent .NET interface with Amazon Bedrock preferred or another real LLM. Validate structured results for all four capabilities. Ground suggestions in fictional policies and authorized data. Isolate untrusted text and minimize data. Label deterministic mock mode clearly. Agents edit and send replies. AI cannot send messages, decide applications or change financial records.

## Decisions and delivery
Follow AGENTS.md for stack and security. Use layered modular monolith, controller DTOs and injected services, local private file storage then private S3. Provision staff separately. Use accessible responsive navy, muted gold and off-white UI with reusable components, loading and empty states. Add shadcn/ui only where useful. Document in Markdown and Mermaid.
- Day 1 covers foundation, authentication/profiles, products, applications, KYC, reviews and notifications.
- Day 2 covers tickets, AI, frontend integration, end-to-end workflows and polish.
- Day 3 covers AWS deployment, security and functional tests, documentation, demo and submission. Seek approval before paid resources.
## Status
Maintain [the learning log](docs/learning-log.md) after every milestone following AGENTS.md. Start with [Milestone 1](docs/learning-log.md#milestone-1-foundation).
Milestones 1 and 2 complete. See [Milestone 2 learning notes](docs/learning-log.md#milestone-2-authentication-and-profiles), docs/progress.md and README.md. Deadline December 20. Identity roles, customer registration, session restoration, logout, own-profile access and three protected React shells are implemented. Staff provisioning is opt-in for Development. Keep .env private and load dev.ps1 before EF or tests. Stop the project API before Windows builds.

Milestone 3 complete locally. See [learning notes](docs/learning-log.md#milestone-3-banking-workflow), [schema and API](docs/architecture.md) and [verified coverage](docs/requirements.md). All five banking outcomes are implemented. Migration 20261219050425_BankingWorkflow adds Products, Applications, Documents, StatusHistory and Notifications. Only active products accept new drafts. Both synthetic proof types are required. Shared BankingOfficer access excludes drafts. Each mutation checks the application version. SupportAgent has no banking or raw document access. Local storage is private and ignored by Git. All 19 tests passed. December 20 submission remains the priority.

Milestones 4 and 5 complete locally. See [tickets](docs/learning-log.md#milestone-4-customer-support), [hybrid AI](docs/learning-log.md#milestone-5-hybrid-agent-assistance), [provider setup](docs/ai-assistant.md) and docs/progress.md. Applied UpdateProductCopy and SupportAndAnalysis. All 41 cases passed. Edge verified the support journey in Mock mode and both banking decisions. Preserve explicit mock indicators, assigned-agent enforcement, manual send, constrained application projection and synthetic-data restrictions. Support agents see no KYC contents.

Next milestone is AWS account and IAM setup, authorized live Comprehend and Bedrock verification, private S3, optional operational SNS and EC2 deployment where feasible. No live AWS inference or SNS implementation yet. Obtain approval before billable operations. Review security, UI, docs and submission by December 20. Before production address malware scanning, orphan reconciliation, HTTPS, proxy trust, key persistence, email verification, recovery and MFA.

## Milestone 6A handoff

The AWS project is temporarily closed for customer verification. A support case is pending. Do not begin 6B until account recovery and explicit user approval for live resources and inference. Keep AWS as target, no replacement account, plan upgrade or permanent keys. Intended region ap-south-1.

6A added Bedrock-only sentiment, configurable schema support, private S3 storage, optional best-effort SNS, temporary login SDK support, Docker Compose HTTPS packaging and IAM examples. Defaults remain Mock, Local and SNS disabled. No schema changes. The private database and production credentials are separate from development. 47 tests and local production HTTPS checks passed. No live AWS authorization, model, storage, message or deployment has been verified.

Read [the study entry](docs/learning-log.md#milestone-6a-aws-adapters-and-deployment) and [AWS guide](docs/aws-deployment.md). After approval verify IAM, account and model access, provision the selected resources, test synthetic workflows, review production staff setup, costs, backup and cleanup, then prepare submission.

## Milestone 7 handoff

Local review complete. See [findings](docs/code-review.md), [walkthrough](docs/demo-script.md), [guide](docs/codebase-guide.md) and [learning entry](docs/learning-log.md#milestone-7-review-and-staff-setup). Staff bootstrap uses provision-staff via stdin in the [runbook](docs/aws-deployment.md#provision-production-staff). No UI redesign, schema or HTTP contract changes. Build, 47 tests, lint, TypeScript, Vite and fresh local Docker HTTPS workflows passed with Mock and Local. Include all 6A and 7 files in submission. Live AWS remains pending recovery and separate approval for 6B. Do not describe offline verification as deployment.

## Groq handoff · 2026-12-20

Current status supersedes earlier account recovery notes. The user reports AWS account setup and EC2, S3 and SNS discovery are available. The Free Plan restricts Comprehend. Bedrock reports NOT_AUTHORIZED, zero on-demand quotas and Operation not allowed. No cloud changes or live verification performed.

Mock stays the default. AI__Provider=Groq uses GROQ_API_KEY in the backend environment and AI__ModelId (default openai/gpt-oss-20b). One strict structured response supplies all four outputs. Existing AWS and Mock paths, assignment checks and human review remain. No database migration. See [setup](docs/ai-assistant.md#groq-setup) and [learning notes](docs/learning-log.md#groq-support-assistant). Build, 50 tests, lint and production frontend build passed offline. Live testing with synthetic tickets remains with the user.

## Groq diagnostics update

The first local Groq audit recorded Unavailable after 1774 ms without token counts. Earlier handling discarded provider evidence. The historical cause remains unknown. Development now logs sanitized failure metadata. Null optional usage counts no longer discard valid output. GPT-OSS uses low effort and Groq defaults to 2048 completion tokens. AWS keeps 900. The ignored .env can supply Groq defaults through dev.ps1. Existing shell values win. See [retry steps](docs/ai-assistant.md#groq-setup). All 56 tests passed offline. User-managed live retry pending.

## Support agent permissions

The project owner confirmed live Groq inference across all four capabilities. This supersedes the pending retry above. The subsequent shared prompt revision clarifies allowed customer guidance, escalation, officer decisions and neutral greetings. The UI numbers actions once. All 57 tests and both builds passed offline. No new live inference or provider changes.
