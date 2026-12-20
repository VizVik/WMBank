# Assessment requirements

The [hosted walkthrough](demo-script.md) used synthetic records. The table distinguishes customer-visible results from internal delivery checks.

| Requirement | Implementation | Hosted evidence |
| --- | --- | --- |
| 1. Registration and profiles | Identity creates a Customer and linked profile | Login, refresh and profile save succeeded |
| 2. Product applications | Savings, card and loan forms with server validation | Savings cases submitted for review |
| 3. KYC uploads | Authorized API and private S3 objects | Officer reviewed proofs. Anonymous and agent downloads were denied |
| 4. Status tracking | Timestamped application history | Customer saw approved and rejected timelines |
| 5. Decision notifications | Persistent customer inbox | Both outcomes appeared in the inbox |
| 6. Ticket summary | Groq structured output | Agent saw a summary for the claimed ticket |
| 7. Suggested reply | Editable draft with explicit send | Agent reviewed and sent it. The reply persisted after reload |
| 8. Sentiment | Server validates the returned label | Agent saw the classification |
| 9. Next-best actions | Ordered recommendations with reasons | Agent reviewed prioritized actions and reasons |

The agent resolved the ticket. The final reload was in the agent session. Local checks also covered cards, loans and corrections. SNS accepted a generic event without a subscriber. See [verification history](progress.md).
