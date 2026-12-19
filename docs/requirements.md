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

All five banking requirements are implemented locally. Shared staff review is limited to BankingOfficer. No real transactions or real identity documents are in scope.

## Milestones 4 and 5 assessment traceability

The five local banking outcomes above remain implemented. The four agent capabilities below complete the nine local functional requirements. Live AWS integration remains unverified.

| Agent capability | Implementation | Evidence |
| --- | --- | --- |
| Ticket summary | Bedrock Converse field or labelled local template | Mock-mode Edge, SDK stub and schema tests |
| Suggested response | Editable, optional insertion followed by explicit sending | Edge verified edited text reaches customer only after send |
| Sentiment | Comprehend DetectSentiment, latest customer message only | Four SDK label mappings and scores tested with stubs. Local Edge showed a mock label without scores |
| Next-best actions | Ordered, validated suggestions grounded in selected policy IDs | Mock Edge, invalid action and policy tests |

Support tickets, linked application context, assignment, follow-ups, status, priority, resolution and reopening are implemented. Cloud adapters and local deployment are implemented. Account authentication, live inference and AWS deployment await recovery and approval.

## Milestone 6A readiness

All nine functional requirements retain their original local coverage. KYC has a private S3 alternative, approval notifications retain the database inbox with optional operational SNS, and sentiment now supports a Bedrock-only path. SDK stubs and the isolated HTTPS deployment were checked locally. Live account verification, AWS policies, S3 access, AI inference, operational delivery and EC2 availability are unverified. Cloud execution remains gated on recovery and separate approval.
