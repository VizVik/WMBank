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
Milestone 1 complete. Identity schema applied, Compose and Vite proxy verified, builds and three tests passed. See docs/progress.md and README.md for evidence and startup. All business functionality and cloud integration remain outstanding. Next milestone is authentication and customer profiles.
