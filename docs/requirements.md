# Assessment requirements
Build a secure .NET Core full-stack application using AWS or Azure. WMBank targets AWS. Use fictional products and synthetic data.

| Role | Required outcome |
| --- | --- |
| Customer | Register, maintain profile, apply for savings, credit card or personal loan products, upload KYC, track history, receive decision notifications and exchange support messages. |
| Banking Officer | Review applications, verify private documents, request corrections and record decisions with reasons. |
| Support Agent | Review conversations and authorized context, inspect summary, sentiment, draft reply and prioritized actions with reasons. Edit and explicitly send replies. |

Enforce ownership, roles and valid transitions on the server. Require verified mandatory KYC before approval. Record actor, reason and time. Never delegate decisions or sending to AI. See PROJECT_CONTEXT.md for lifecycle, security decisions and milestones.
