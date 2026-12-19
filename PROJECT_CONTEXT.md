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
