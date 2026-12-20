# WMBank

**Live Application: https://wmbank.duckdns.org**

WMBank lets customers apply for banking products and follow each decision. Officers review applications and documents in one place. Support agents use AI to prepare replies while retaining responsibility for what customers receive.

**Use synthetic information and documents only.** This assessment does not open accounts or transfer funds. The hosted site is scheduled for retirement by January 17, 2027.

## Reviewer access and workflows

Customers can [register directly](https://wmbank.duckdns.org/register). Reviewers can request staff credentials privately from the project owner and [sign in](https://wmbank.duckdns.org/login). See the [walkthrough](docs/demo-script.md).

| Portal | Workflow |
| --- | --- |
| WM Personal | Create a profile, apply for a savings account, credit card or personal loan, upload identity and address proofs, track the timeline and receive approval or rejection notices. Open a support ticket if needed. |
| WM Operations | Review submitted cases, verify required proofs, request corrections or record a decision. Customers can correct and resubmit returned cases. |
| WM Assist | Claim a ticket and review its summary, customer sentiment, suggested response and prioritized next steps with reasons. The agent can edit the draft and must explicitly send it. |

## Architecture and technology

React, TypeScript, Vite and Tailwind CSS provide the interface. ASP.NET Core 10 controllers use Identity, Entity Framework Core and Npgsql. Docker Compose runs the application on a single Ubuntu EC2 instance in Mumbai.

```mermaid
flowchart LR
  Browser[React in browser] -->|HTTPS| Caddy
  subgraph EC2[Ubuntu EC2]
    Caddy --> API[ASP.NET Core]
    API --> DB[(PostgreSQL 17)]
  end
  API -->|Private documents| S3[Amazon S3]
  API -->|Generic decision events| SNS[Amazon SNS]
  API -->|Redacted ticket context| Groq
```

The hosted assistant uses Groq with `openai/gpt-oss-20b` for all four outputs in one structured request. The server validates responses and keeps manual replies available on failure. Bedrock and Comprehend adapters are inactive because the AWS account restricts inference.

## Run locally

Use PowerShell from the repository root with .NET SDK 10, Node.js 26, npm 11 and Docker Desktop running Linux containers.

```powershell
. .\dev.ps1
docker compose up -d --wait db
dotnet tool restore
dotnet ef database update --project backend/WMBank.Api
dotnet run --project backend/WMBank.Api
```

In a second terminal at the repository root, start Vite.

```powershell
npm.cmd --prefix frontend ci
npm.cmd --prefix frontend run dev
```

Open [local registration](http://127.0.0.1:5173/register) or [service status](http://127.0.0.1:5173/status). For local staff accounts, follow [staff setup](docs/aws-deployment.md#local-development-staff).

The first command creates an ignored `.env` with a generated database password. Keep it while the database volume exists. Local files and the deterministic Mock assistant work without cloud credentials. For optional [Groq setup](docs/ai-assistant.md#groq-setup), edit these entries privately and restart the API in a fresh terminal.

```dotenv
AI__Provider=Groq
AI__ModelId=openai/gpt-oss-20b
GROQ_API_KEY=<your-private-key>
```

## Testing

Stop the local API, leave PostgreSQL running and use the API terminal.

```powershell
dotnet build
dotnet test --no-build
npm.cmd --prefix frontend run lint
npm.cmd --prefix frontend run build
```

All 57 xUnit tests passed. Integration tests use disposable PostgreSQL databases and simulated providers. The [hosted walkthrough](docs/requirements.md) separately verified all nine requirements with synthetic data.

## Security and limits

Identity uses HttpOnly cookies, antiforgery tokens, login throttling and server-side role and ownership checks. Approval requires verified proofs. Files are validated and served through authorized endpoints. The PostgreSQL inbox records decisions. SNS carries a generic event without customer details.

This single-host deployment has no automatic failover. Upload checks do not scan for malware. Email verification, password recovery and MFA are deferred. Redaction is best effort, and an agent must check AI output.

## Repository

| Path | Contents |
| --- | --- |
| `backend/WMBank.Api/` | Controllers, services, models, configuration and migrations |
| `frontend/src/` | React portals, forms, routes and API client |
| `tests/WMBank.Tests/` | Unit and integration tests |
| `docs/` | [Architecture and ER diagrams](docs/architecture.md), [deployment](docs/aws-deployment.md), [code guide](docs/codebase-guide.md) and [learning log](docs/learning-log.md) |
