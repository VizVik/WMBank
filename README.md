# WMBank

A .NET 10 banking application for synthetic data. Decisions update application records only. No financial transactions occur.

| Portal | Workflow |
| --- | --- |
| WM Personal · Customer | Register and edit a profile, apply for savings, a card or a loan, upload private KYC proofs, track status and receive approval or rejection notifications. Open support tickets. |
| WM Operations · BankingOfficer | Review submitted cases, inspect and verify proofs, request corrections or record a final decision. |
| WM Assist · SupportAgent | Claim a ticket, review a summary and sentiment, edit a suggested response and assess prioritized next-best actions with reasons. Only a human sends replies. |

```mermaid
flowchart LR
  UI[React / TypeScript / Tailwind] --> Proxy[Vite in development or Caddy HTTPS]
  Proxy --> API[ASP.NET Core controllers + Identity]
  API --> Services[Workflow services]
  Services --> EF[EF Core / Npgsql] --> PG[(PostgreSQL)]
  Services --> Files[Private files or S3]
  Services --> AI[Mock or Bedrock with optional Comprehend]
  Services --> SNS[Optional SNS]
```

See [ER diagrams and lifecycle](docs/architecture.md), [walkthrough](docs/demo-script.md), [code guide](docs/codebase-guide.md), [review](docs/code-review.md) and [learning log](docs/learning-log.md).

## Local setup
Use PowerShell at the Git root with .NET SDK 10, Node 26, npm 11 and Docker Desktop running Linux containers. The first command creates an ignored .env if absent and loads it into this shell. Use simple unquoted values. Keep the password stable while the volume exists.

```powershell
. .\dev.ps1
docker compose up -d --wait db
dotnet tool restore
dotnet restore
dotnet ef database update --project backend/WMBank.Api
dotnet run --project backend/WMBank.Api
```

In a second terminal at the root run

```powershell
npm.cmd --prefix frontend ci
npm.cmd --prefix frontend run dev
```

Open http://127.0.0.1:5173/register and use a synthetic email. Choose 12–128 characters with uppercase, lowercase, a digit and a symbol. Sign in at /login, edit /customer/profile, reload and sign out. Check both services at /status. Vite proxies /api to http://127.0.0.1:5080. Try /api/health/live and /api/health/ready on either port. The development OpenAPI document is at http://127.0.0.1:5080/openapi/v1.json. PostgreSQL listens on 127.0.0.1:5432 by default.

For repeat starts load dev.ps1 again, start Compose and run both servers. Repeat database update after migration changes. Use Ctrl+C in each terminal and docker compose stop db to stop without deleting data.

## Demo staff for review
Before starting the API, run the following in its PowerShell terminal. Use distinct synthetic addresses and new passwords following the registration policy. Get-Credential prompts locally without putting passwords in shell history.

```powershell
$officer = Get-Credential -UserName 'officer@example.test' -Message 'New demo officer password'
$agent = Get-Credential -UserName 'agent@example.test' -Message 'New demo agent password'
$env:Demo__BankingOfficer__Email = $officer.UserName
$env:Demo__BankingOfficer__Password = $officer.GetNetworkCredential().Password
$env:Demo__SupportAgent__Email = $agent.UserName
$env:Demo__SupportAgent__Password = $agent.GetNetworkCredential().Password
dotnet run --project backend/WMBank.Api
```

Only Development reads these settings. Each pair is optional. Use a dedicated terminal since child processes inherit the plaintext environment. Close it after stopping the API. Subsequent starts need no demo settings. Accounts persist and startup neither resets passwords nor promotes existing customers. A conflicting role stops initialization. Sign in at /login for /officer or /support. If PostgreSQL was unavailable at startup, restart the API when healthy to initialize roles.

If setup fails, inspect the Development console for the failed operation and Identity codes. For example, PasswordTooShort requires at least 12 characters. Use 12–128 characters with uppercase, lowercase, a digit and a symbol. Get-Credential avoids PowerShell interpolation of special characters. Re-entering different credentials for an existing user does not reset their original password. Do not paste credentials into logs, source files or the browser console.

## Storage and deployment limits
Private files default to backend/WMBank.Api/kyc-storage, excluded from Git and outside wwwroot. Keep any Storage__Root override private and outside served or synced directories. Storage__MaxBytes defaults to 5242880 per file. The UI describes the default. The server checks extension, MIME and signature for PDF, PNG and JPEG. Signature checks cannot guarantee harmless content. S3 is optional. No malware scanner or OCR is installed.

Replacing a proof swaps its key on commit and then removes the old file. Failed saves trigger cleanup. A crash, ambiguous database commit or failed deletion can leave storage inconsistent. Reconcile keys against Documents.StorageKey and back up both database and files before manual cleanup. No automated orphan reconciliation or document version archive exists. Officers share non-draft cases and see the current profile. Lists are unpaginated and inbox counts refresh on navigation. This local demo has no email, SMS, live push or real underwriting.

## Checks
Stop the API with Ctrl+C before rebuilding on Windows to avoid locked executables. Keep Compose running.
```powershell
. .\dev.ps1
dotnet build
dotnet test
npm.cmd --prefix frontend run lint
npm.cmd --prefix frontend run build
```

Identity tests create, migrate and remove a unique wmbank_test_ database on local PostgreSQL. The local role needs database creation rights. Health tests simulate an outage. ConnectionStrings__Default overrides application database settings, so leave it unset for local setup.

Identity uses HttpOnly cookies, antiforgery tokens and server-side role and ownership checks. HTTP cookies are allowed for loopback development only. Deployment requires HTTPS, trusted proxy configuration and durable data protection keys. Registration reports duplicate emails. Login failures are generic, with a 15-minute lockout after five failures. Registration and login share 20 requests per IP per minute. Session cookies have a 30-minute sliding lifetime. Email verification, password recovery, MFA and immediate revocation of copied cookies remain deferred.

## AI and AWS

The offline default `AI__Provider=Mock` uses rules. AWS adapters are implemented and tested offline with mocked SDK calls. Live inference, IAM permissions, storage, delivery and deployment remain unverified pending account recovery and explicit approval. AWS mode requires `AI__Provider=AWS`, `AI__Region`, an authorized `AI__ModelId` and SDK credentials. Choose Comprehend or Bedrock with `AI__SentimentProvider`. Never assume access to cross-region profiles. See [AI configuration](docs/ai-assistant.md) and [AWS deployment guide](docs/aws-deployment.md).

## Production Docker preview

The development workflow above is unchanged. For the isolated Docker stack first generate .env.production with two random passwords using the [startup block](docs/aws-deployment.md#run-the-production-image-locally). Keep this file private. Then run from PowerShell at the repository root.

```powershell
$dc = @('compose','--env-file','.env.production','-f','compose.production.yml')
docker @dc build
docker @dc up -d --wait db
docker @dc run --rm api migrate
if ($LASTEXITCODE) { throw 'Migration failed' }
docker @dc up -d --wait
docker @dc ps
```

[Provision staff via stdin](docs/aws-deployment.md#provision-production-staff) before a staff walkthrough. Open https://localhost:8443/login with the local Caddy CA trusted only for testing. Stop with `docker @dc down` to preserve data. Production uses an independent database. This preview uses Mock, Local storage and disabled SNS by default. No AWS account is needed. The [6A study guide](docs/learning-log.md#milestone-6a-aws-adapters-and-deployment) explains how the pieces fit.
