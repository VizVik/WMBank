# WMBank

**[Live application](https://wmbank.duckdns.org) · [Technical documentation (PDF)](docs/WMBank_Technical_Documentation.pdf) · [Watch the walkthrough (MP4, 3:22)](WMBank-Walkthrough.mp4)**

WMBank lets customers apply for banking products and track their applications. Banking officers review applications and documents, while support agents use an AI assistant to help answer customer questions.

## Reviewer access

Customers can [register directly](https://wmbank.duckdns.org/register). Banking Officers and Support Agents can [sign in](https://wmbank.duckdns.org/login) with the credentials shared privately by the project owner.

## Features

- **WM Personal** — Manage a profile, apply for a savings account, credit card or personal loan, upload KYC documents and track decisions in the inbox.
- **WM Operations** — Review applications, verify documents, request corrections and approve or reject cases.
- **WM Assist** — Read ticket summaries, check customer sentiment and review suggested replies and prioritized actions. Agents edit and send replies themselves.

## Tech stack

- React, TypeScript, Vite and Tailwind CSS
- C#, ASP.NET Core 10, Identity, Entity Framework Core and PostgreSQL
- Docker Compose, Caddy, AWS EC2, S3 and SNS
- Groq with `openai/gpt-oss-20b` on the hosted site

The video follows one application across all three roles using the local Mock assistant. The [hosted walkthrough](docs/requirements.md) verified all nine requirements, including live Groq inference.

## System architecture

```mermaid
flowchart TD
    UI[React customer, officer and support portals] -->|HTTPS| Proxy[Caddy]
    Proxy --> API[ASP.NET Core API]
    API --> DB[(PostgreSQL)]
    API -->|Private documents| S3[Amazon S3]
    API -->|Decision events| SNS[Amazon SNS]
    API -->|Support assistance| Groq[Groq]
```

Caddy, the API and PostgreSQL run on one AWS EC2 instance using Docker Compose.

## Getting started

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

All 57 xUnit tests passed. Integration tests use isolated PostgreSQL databases and simulated AI providers.

## Documentation

[Architecture](docs/architecture.md) · [AWS deployment](docs/aws-deployment.md) · [AI assistant](docs/ai-assistant.md) · [Code guide](docs/codebase-guide.md)
