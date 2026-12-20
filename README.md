# WMBank

WMBank lets customers apply for banking products and track their applications. Banking officers review applications and documents, while support agents use an AI assistant to help answer customer questions.

## Reviewer access

Use the [sign-in page](http://127.0.0.1:5173/login) for staff accounts. Customers can [register directly](http://127.0.0.1:5173/register).

| Role | Email |
| --- | --- |
| Banking Officer | `officer1@wmbank.com` |
| Support Agent | `agent1@wmbank.com` |

On a fresh installation, [Getting started](#getting-started) creates both accounts and displays their passwords in your terminal. For an existing installation, ask the owner for access. For deployment, follow the [staff setup guide](docs/aws-deployment.md#provision-production-staff).

## Features

- **WM Personal** — Customers manage their profiles, apply for savings accounts, credit cards or personal loans, upload KYC documents, track decisions and receive notifications.
- **WM Operations** — Officers verify documents, request corrections and approve or reject applications with a reason.
- **WM Assist** — Agents review ticket summaries, customer sentiment, suggested replies and prioritized next steps. Agents edit and send replies themselves.

Use synthetic customer details and documents for the [three-portal walkthrough](docs/demo-script.md).

## Tech stack

- React, TypeScript, Vite and Tailwind CSS
- C#, ASP.NET Core 10, Identity and Entity Framework Core
- PostgreSQL, Docker Compose and xUnit

## Architecture

```mermaid
flowchart LR
  React --> API[ASP.NET Core]
  API --> DB[(PostgreSQL)]
  API -.-> Groq
  API -.-> AWS[Amazon S3, Bedrock, Comprehend and SNS]
```

The [architecture guide](docs/architecture.md) covers the database and application lifecycle.

## Getting started

Install the .NET 10 SDK, Node.js 26 with npm and Docker Desktop. Start Docker Desktop, then run these commands in PowerShell from the repository root.

```powershell
. .\dev.ps1
docker compose up -d --wait db
dotnet tool restore
dotnet ef database update --project backend/WMBank.Api
```

Run this once on a **fresh local database**. Save the generated passwords privately. Running it again generates new values but cannot reset existing accounts.

```powershell
$staff = @{ BankingOfficer = 'officer1@wmbank.com'; SupportAgent = 'agent1@wmbank.com' }
foreach ($role in $staff.Keys) {
    $password = [guid]::NewGuid().ToString('N') + 'Az1!'
    @($staff[$role], $password) | dotnet run --project backend/WMBank.Api -- provision-staff $role
    if ($LASTEXITCODE) { throw "Could not create $role" }
    Write-Host "$role password is $password"
}
Remove-Variable password
```

Start the API in the same terminal. For Groq, [configure the ignored .env file](docs/ai-assistant.md#groq-setup) once and restart in a fresh terminal.

```powershell
dotnet run --project backend/WMBank.Api
```

In a second PowerShell terminal, start the frontend from the repository root.

```powershell
npm.cmd --prefix frontend ci
npm.cmd --prefix frontend run dev
```

Open [WMBank](http://127.0.0.1:5173). The local setup uses private file storage and a rule-based mock assistant. No AWS account is required.

## Testing

All 57 xUnit tests passed in the last verified run. Leave PostgreSQL running, stop the API with Ctrl+C and run the following in the same terminal.

```powershell
dotnet test
```

## Groq and AWS

WMBank supports Amazon S3 for private documents, Bedrock for AI assistance, Comprehend for sentiment analysis and SNS for optional operational notifications.

Groq provides all four assistant features in one request using `openai/gpt-oss-20b` by default. Live Groq inference was verified for all four features. The default local configuration uses Mock, and automated tests simulate provider responses.

AWS account access is restored. Comprehend and Bedrock inference remain restricted. AWS deployment is pending.

See the [AI configuration guide](docs/ai-assistant.md) and [AWS deployment guide](docs/aws-deployment.md).
