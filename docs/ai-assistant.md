# WM Assist

## Execution boundary

The local default is Mock. The production adapters compile against AWSSDK.Comprehend and AWSSDK.BedrockRuntime 4.1.100.1. No live inference, AWS account access, subscriptions or paid resources were used for this milestone.

```mermaid
flowchart TD
  Agent -->|Explicit Analyze POST| Access[Role, assignment and version checks]
  Access --> Context[Project authorized facts, select policies and redact text]
  Context -->|Latest customer text| Tone[Comprehend or Bedrock classifier]
  Context --> Combined[Groq combined analysis]
  Combined --> Validate
  Context --> Generate[Bedrock Converse]
  Tone -->|Optional label| Generate
  Generate --> Validate[Validate JSON and policy references]
  Tone --> Review[Agent review]
  Validate --> Review
  Review -->|Optional insert and edit| Draft[Reply composer]
  Draft -->|Explicit send| Messages[Authorized ticket messages]
```

### Local test mode

In the API PowerShell terminal set `$env:AI__Provider = 'Mock'` before starting the API, or use the checked-in default. The local classifier uses keywords and returns no scores. The local generator uses category, status and policy templates. No local model is running. The interface labels both providers. Use English synthetic requests only.

### Groq setup

The project owner verified live Groq inference for ticket summaries, suggested responses, sentiment and prioritized actions with reasons. The subsequent prompt revision was tested offline. Both Groq and Bedrock now instruct agents to explain permitted customer actions and escalate unresolved issues. Customers replace proofs and resubmit corrections. Officers make decisions. Agents cannot promise approval dates. Drafts use a neutral greeting without a name placeholder.

Edit the ignored .env in the repository root once. Keep the POSTGRES lines. Add or update these three entries, replacing the empty key value privately in your editor. Use one unquoted value per line.

```dotenv
AI__Provider=Groq
AI__ModelId=openai/gpt-oss-20b
GROQ_API_KEY=
```

Start a new PowerShell terminal at the root after each edit. Existing process variables take priority. The key is plaintext in this local file and the backend process environment. Keep both private. Never use a VITE_ prefix. Production continues to use injected environment variables.

```powershell
. .\dev.ps1
if ([string]::IsNullOrWhiteSpace($env:GROQ_API_KEY)) { throw 'Groq key missing' }
docker compose up -d --wait db
dotnet run --project backend/WMBank.Api
```

Start Vite separately using the [README](../README.md#getting-started). Use synthetic tickets only. Claim an open ticket as Support Agent and select Generate assistance. Review all outputs before sending. Groq receives the authorized redacted conversation and latest customer text for sentiment in one request. Redaction is best effort.

The model must support [strict JSON schema](https://console.groq.com/docs/structured-outputs). GPT-OSS uses [low reasoning effort](https://console.groq.com/docs/reasoning) with a default 2048 completion tokens shared by reasoning and output. AI__MaxTokens overrides the budget. The timeout defaults to 25 seconds. No automatic retry or Mock fallback occurs.

In Development, search the API terminal for `Groq failure`. Only share the sanitized category, status, code, request ID, finish reason and counts. Missing fields mean the provider did not supply usable metadata. Never share raw logs or .env.

- MissingOrInvalidKey or HTTP 401 — check the entry privately and restart in a fresh terminal.
- RequestRejected — check the code against the selected model and schema.
- RateLimit (429) — wait before retrying. A local endpoint 429 can also occur before Groq runs.
- Truncated — finish reason length means incomplete output. Compare reasoning and completion counts with the budget.
- InvalidJsonOrSchema, InvalidSentiment or InvalidGeneration — validation rejected the result. Reply manually.
- TimeoutOrCancellation, Transport or ProviderFailure — check connectivity or retry later.

### AWS configuration for a later approved run

Do not enable paid calls before approval. Use an authorized AWS profile locally and an IAM instance role on EC2. Never put access keys into source code, prompts, frontend variables or logs. These values illustrate an candidate India inference profile, subject to account access and region restrictions.

```powershell
$env:AI__Provider = 'AWS'
$env:AI__Region = 'ap-south-1'
$env:AI__SentimentProvider = 'Bedrock'
$env:AI__NativeSchema = 'true'
$env:AI__ModelId = 'in.anthropic.claude-haiku-4-5-20251001-v1:0'
$env:AI__ContextChars = '4000'
$env:AI__MaxTokens = '900'
$env:AI__TimeoutSeconds = '25'
# AWS_PROFILE may point at an already authorized named profile.
```

Restart the API after changes. Use the SDK credential chain. Check [Haiku 4.5 profile and regional routing](https://docs.aws.amazon.com/bedrock/latest/userguide/model-card-anthropic-claude-haiku-4-5.html), [model access and Marketplace prerequisites](https://docs.aws.amazon.com/bedrock/latest/userguide/model-access.html) and provider onboarding before use. Verify permissions for comprehend:DetectSentiment only if enabled and bedrock:InvokeModel on the applicable profile and destination models. Confirm allowed cross-region processing and applicable organization policies. Initial schema compilation may require a longer timeout. After approval test one synthetic ticket, confirm returned provider labels, scores, schema and usage against the audit row and verify no automatic reply. Live credentials, access, billing and regional behavior have not been tested.

## Input boundaries and grounding

Only the assigned agent of an unresolved ticket can generate. Eight requests per minute per agent are allowed per API process. Each provider gets its own cancellation deadline, clamped to 1–120 seconds, and the SDK may retry once. One service failure allows the other to finish. No cloud error triggers a mock fallback. Outcomes are Complete, GenerationOnly, SentimentOnly and Unavailable. The agent can always use manual replies on an active claim.

[DetectSentiment](https://docs.aws.amazon.com/comprehend/latest/APIReference/API_DetectSentiment.html) receives at most 1,500 UTF-16 units from the most recent customer message after local filtering, in English. Agent messages are excluded. Comprehend supplies the dominant Positive, Negative, Neutral or Mixed label and its available score vector. Scores are model outputs, not guaranteed probabilities of correctness.

[Converse](https://docs.aws.amazon.com/bedrock/latest/APIReference/API_runtime_Converse.html) gets the product, current status, proof type and verification status, optional sentiment label and selected policies as system data. The customer-entered subject, category and up to eight recent customer and agent turns are separately serialized in the user message. Conversation budget is clamped to 500–8,000 characters plus the bounded subject. No application IDs, names from profiles, document bytes, storage keys, raw officer remarks or authentication fields are selected. Common email, phone, identification, account and key patterns are redacted. Messages with secret keywords are withheld. Free text can still contain personal details or obfuscated secrets. Never submit genuine data. Review data handling before live use.

The fictional WMBank policy set in SupportContextBuilder uses category and verified status rules. WM-REVIEW covers pending review, WM-KYC verification, WM-PROOF replacement, WM-FIX corrections, WM-FINAL final decisions, WM-PRODUCT product questions, WM-ACCESS account issues and WM-ESC escalation. This is lightweight policy grounding without embeddings.

## Output and oversight

The shared prompt (wm-support-v2 for Bedrock and wm-combined-v2 for Groq) separates untrusted messages from trusted instructions. The model receives no executable tools. The adapter requests [native JSON schema output](https://docs.aws.amazon.com/bedrock/latest/userguide/structured-output.html) with temperature 0.2 and 256–1,800 output tokens. Use a model supporting Converse and this format when native schemas are enabled. Truncated, oversized or malformed responses fail closed. Validation checks required fields, text bounds, one to five numbered actions, allowed CHECK, CLARIFY, UPDATE and ESCALATE codes and unique references from the supplied policies. Structural validation cannot guarantee factual accuracy or prevent all prompt injection. React renders plain text. The agent must check facts and edit before explicit sending.

The UI checks versions after analysis and before insertion. Sending a linked draft rechecks ticket, agent and application version. Refresh if stale. The server records the assisted flag for linked replies. Manual copy and paste cannot be reliably attributed. Audit rows store ticket and agent IDs, versions, providers, model, prompt version, timing, outcome and token counts when returned on successful generation. They contain no full prompt, generated text or raw error payload. Ordinary ticket messages remain in the conversation.

## Synthetic evaluation protocol

AiTests.SyntheticCases checks 12 deterministic examples covering positive thanks, product inquiry, delayed review, mixed feedback, pending proof, unreadable proof, failed login, insufficient context, attempted instruction override, email and number redaction, profile correction and positive status feedback. Assertions cover expected local tone, policy selection, explicit absence of an application, bounded drafts, no approval instruction and an escalation option. Separate tests cover rejected proof and correction context, SDK mapping and malformed outputs. These tests check contracts and selected grounding properties. They cannot measure model accuracy, natural-language faithfulness or the usefulness of a live response.

For live evaluation after approval, compare each summary against only provided facts, check tone and scores, review draft relevance and ordered actions, check cited policies and escalation when details are missing, and flag any instruction following from hostile content. Record reviewer findings separately. No live quality scores are reported.

## Local results · 2026-12-19

All 12 deterministic cases passed their specified assertions. SDK stubs verified four sentiment labels, numeric mapping, schema request structure, malformed and invalid generation rejection and simulated timeouts. Integration tests verified partial and complete provider failures with manual replies. Edge verified labelled local output for a linked rejected savings application, including WM-FINAL guidance, summary, negative tone, editable response and actions. No AWS model quality or real confidence measurements were collected.

## Milestone 6A provider selection

| Configuration | Sentiment | Summary, reply and actions |
| --- | --- | --- |
| AI__Provider=Mock | Labelled keyword classifier | Labelled local rules |
| AI__Provider=AWS and AI__SentimentProvider=Comprehend | DetectSentiment and returned scores | Bedrock Converse |
| AI__Provider=AWS and AI__SentimentProvider=Bedrock | Bedrock Converse classification, no numeric scores | A second Bedrock Converse request |

The classifier uses the same latest-customer-only redaction boundary and an 80-token limit. It accepts exactly one JSON label from the four categories. AI__SentimentModelId optionally overrides AI__ModelId for classification. AI__NativeSchema defaults to true. Set it to false only for a compatible Converse model without native structured output. The schema then travels in the trusted instructions and validation still runs. Use models supporting system messages and the configured temperature. The two calls share the configured region and schema mode. Audit token counts refer to generation only. Bedrock-only mode can incur two call charges. A failure never switches to Mock.

AWS SDK for .NET v4 supports [login-session credentials](https://docs.aws.amazon.com/sdkref/latest/guide/feature-login-credentials.html) and [profile and instance-role resolution](https://docs.aws.amazon.com/sdk-for-net/v4/developer-guide/creds-assign.html). AWSSDK.Signin is included. Offline tests resolved synthetic named session credentials and constructed a login provider. They did not refresh a real CLI login, call IMDS or test authorization. No live AWS traffic was requested.
