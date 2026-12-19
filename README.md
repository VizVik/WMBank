# WMBank
WMBank is an assessment demonstration. Use synthetic data and synthetic documents only. The application includes customer banking workflows, persistent notifications, support tickets and agent-reviewed assistance. No money moves, accounts open or credit is issued.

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

## Demonstration workflow
1. Register a synthetic customer at /register. Sign in and complete name, phone, street, city and postal code under /customer/profile.
2. Open /customer/products and start an active product. Save the draft. Savings needs purpose and occupation. Cards need employment type and limit. Loans need amount, purpose and term. Use 1–1,000,000 demo INR with up to two decimal places and 1–60 whole months.
3. Upload one synthetic identity image and one synthetic address image separately. A small PNG containing fictional text works. Submit and note the WM reference. Never upload real identification.
4. Sign out and sign in as the demo officer. In /officer search the shared queue by reference, open the case, begin review and inspect each attachment. Verify both and approve, reject with a reason, or request corrections. Rejecting an individual proof requires remarks. Return the case for correction so the customer can replace it.
5. Sign back in as the customer. Check /customer/inbox and follow the application link to the timeline. For returned cases, save changes, replace rejected files and resubmit. Officers begin review again. Approval and rejection are final.

## Storage and deployment limits
Private files default to backend/WMBank.Api/kyc-storage, excluded from Git and outside wwwroot. Keep any Storage__Root override private and outside served or synced directories. Storage__MaxBytes defaults to 5242880 per file. The UI describes the default. The server checks extension, MIME and signature for PDF, PNG and JPEG. Signature checks cannot guarantee harmless content. No malware scanner, OCR or S3 provider is installed.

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

HTTP cookies are allowed for loopback development only. Deployment requires HTTPS, trusted proxy configuration and durable data protection keys. Registration reports duplicate emails. Login failures are generic, with a 15-minute lockout after five failures. Registration and login share 20 requests per IP per minute. Session cookies have a 30-minute sliding lifetime. Email verification, password recovery, MFA and immediate revocation of copied cookies remain deferred.

See [architecture](docs/architecture.md), [requirements](docs/requirements.md), [learning log](docs/learning-log.md#milestone-2-authentication-and-profiles) and [progress](docs/progress.md).

## Customer support and WM Assist

Run the migrations and start both servers as above. The API defaults to Mock. No AWS keys or paid calls are needed. For a local walkthrough use separate browser profiles or sign out between roles.

1. At /customer/support select New ticket. Choose a category, optionally link your own application, enter a subject and a short message, then create the ticket.
2. Sign in as SupportAgent at /login. At /support search by subject, open the ticket, inspect the linked status and claim it. Only the assigned agent can analyze or edit.
3. Generate assistance. Inspect the provider labels, sentiment, summary, policies and actions. Local rules return no numeric scores. Insert the draft, edit it and choose Send reply. Manual typing works independently.
4. Return as the customer to read the response and follow up. Refresh to see later activity. The agent can resolve the ticket and the customer can reopen it.

Use `$env:AI__Provider = 'Mock'` in the API shell to select local providers explicitly. See [hybrid AI setup](docs/ai-assistant.md) for AWS settings and limitations. The [support API and diagrams](docs/architecture.md#milestones-4-and-5) describe the shared queue. SNS, S3 and deployment are deferred.
