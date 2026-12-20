# WMBank handoff

## Submission status

The [public application](https://wmbank.duckdns.org) runs on AWS in Mumbai. The [requirements matrix](docs/requirements.md) maps all nine assessment requirements to implementation and evidence. The hosted walkthrough used synthetic data. See the [technical report](docs/WMBank_Technical_Documentation.pdf) and [local walkthrough](docs/WMBank-Walkthrough.mp4). Cleanup requires separate owner approval.

## Scope and architecture

One .NET 10 application serves React and an ASP.NET Core controller API. Identity provides Customer, BankingOfficer and SupportAgent roles. Public registration creates only customers. EF Core and Npgsql persist profiles, products, applications, proof metadata, history, notifications, support conversations and analysis metadata in PostgreSQL. See [architecture](docs/architecture.md).

- Customers maintain their profile, apply for savings accounts, credit cards or personal loans, upload synthetic proofs, view status and decisions, and contact support.
- Officers review non-draft cases. Draft becomes Submitted, then UnderReview. Approval requires verified mandatory documents. Rejection and correction requests require reasons. NeedsCorrection allows edits and resubmission. Each transition records actor, reason and UTC time. Version checks protect against concurrent changes.
- Agents claim tickets, see limited linked context, request a summary, sentiment, editable response and prioritized actions with reasons, and explicitly send reviewed replies. They cannot access proof files or decide applications.

## Operating decisions

- Development uses Vite, Docker PostgreSQL, local private storage and Mock by default. Use [README](README.md) for setup. Keep secrets and deployment inventories outside Git.
- Production uses Caddy HTTPS, Ubuntu EC2, encrypted private S3 objects and a standard SNS topic for generic events. The inbox is authoritative. Publishing was verified without subscriber delivery.
- Groq is active. Comprehend and Bedrock inference are restricted on this account. Never silently substitute Mock. Preserve authorization, redaction, validated structured output and human review.
- Keep the Free Plan and monitor credits. Do not upgrade subscriptions or create resources without explicit approval. The database and protection keys rely on persistent host storage.

## Handoff

See [verification history](docs/progress.md), [deployment operations](docs/aws-deployment.md), [security review](docs/code-review.md) and [learning log](docs/learning-log.md). Preserve existing records and reviewer accounts. Use synthetic data exclusively. Known limitations include single-host availability, manual backup and orphan reconciliation, no malware scanner, no MFA or password recovery and best-effort AI redaction.

The assessment scope is complete. Continue following AGENTS.md for any future work.
