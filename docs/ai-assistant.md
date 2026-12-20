# WM Assist

Agents claim tickets before requesting assistance. The server checks authorization and the ticket version. It sends limited, redacted context, separates customer text from trusted instructions and excludes document contents. Treat ticket text as untrusted. Redaction has limits. Use only synthetic data.

### Groq setup

For optional local inference, follow the [README](../README.md) and edit the ignored root .env privately. Use AI__Provider=Groq, AI__ModelId=openai/gpt-oss-20b and a server-only GROQ_API_KEY. Open a fresh PowerShell terminal, dot-source dev.ps1 and restart the API. Explicit environment settings take precedence. Never put keys in Vite variables.

The hosted deployment uses Groq. GroqAssistant.GenerateAsync makes one OpenAI-compatible request with a strict JSON schema. GPT-OSS uses low reasoning effort and a default completion budget of 2048 tokens. The server checks completion, structure, sentiment and business rules before displaying the summary, sentiment, draft and ordered actions with reasons.

### Review and failures

Compare recommendations with the linked case. Agents can guide or escalate. Customers replace proofs and resubmit. Officers decide cases. Never promise approval or timing. Inserting a draft populates the editor. Sending is a separate human action.

If output is unavailable, reply manually or retry later. Check provider configuration, timeouts, rate limits and truncated or invalid responses. Development diagnostics use safe categories and provider metadata. Keep prompts, keys and response bodies out of logs. The application never silently falls back to Mock.

### Other providers

AI__Provider=Mock selects deterministic local rules. Bedrock generation with Bedrock or Comprehend sentiment remains available in code but restricted on the hosting account. The [runtime policy](iam-runtime.example.json) grants no AI permissions.

The hosted [walkthrough](requirements.md) verified all four Groq outputs and persistence of a reviewed reply. Automated tests use simulated providers.
