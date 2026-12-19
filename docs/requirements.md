# Assessment requirements
Build a secure .NET Core full-stack application using AWS or Azure. WMBank targets AWS. Use fictional products and synthetic data.

| Role | Required outcome |
| --- | --- |
| Customer | Register, maintain profile, apply for savings, credit card or personal loan products, upload KYC, track history, receive decision notifications and exchange support messages. |
| Banking Officer | Review applications, verify private documents, request corrections and record decisions with reasons. |
| Support Agent | Review conversations and authorized context, inspect summary, sentiment, draft reply and prioritized actions with reasons. Edit and explicitly send replies. |

Enforce ownership, roles and valid transitions on the server. Require verified mandatory KYC before approval. Record actor, reason and time. Never delegate decisions or sending to AI. See PROJECT_CONTEXT.md for lifecycle, security decisions and milestones.

## Milestone 3 assessment traceability

| Official banking requirement | Local implementation | Verified evidence |
| --- | --- | --- |
| Register and create profiles | Identity registration, login and own-profile editing | Edge registration and profile save, AuthTests |
| Apply for products | Three seeded products, drafts, validation and submission | Savings in Edge, card and loan submission in BankingTests |
| Upload KYC | Two private synthetic proof slots, protected attachment download, officer verification | Edge PNG uploads and download, automated validation, authorization and replacement tests |
| Track status | Customer list, timeline, review and reasoned decisions | Approval and rejection timelines in Edge, correction and resubmission in BankingTests |
| Receive decisions | Persistent scoped inbox, links, read markers and unread count | Edge approval and rejection notices, automated ownership and duplicate prevention |

All five banking requirements are implemented locally. Shared staff review is limited to BankingOfficer. No real transactions or real identity documents are in scope. Support tickets, the four AI capabilities and AWS deployment remain outstanding for the full assessment.
