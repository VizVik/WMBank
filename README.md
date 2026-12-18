# WMBank
Milestone 2 adds ASP.NET Core Identity sign-in, Customer registration, editable personal profiles and three role-specific React workspaces. Use fictional data only. Banking features come next.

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

## Optional demo staff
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
