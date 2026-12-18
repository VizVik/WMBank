# WMBank
Milestone 1 provides a React service status page and ASP.NET Core 10 API with PostgreSQL-backed Identity infrastructure. No login or banking workflows yet.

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

Open http://127.0.0.1:5173 and check both services. Vite proxies /api to http://127.0.0.1:5080. Try /api/health/live and /api/health/ready on either port. The development OpenAPI document is at http://127.0.0.1:5080/openapi/v1.json. PostgreSQL listens on 127.0.0.1:5432 by default.

For repeat starts load dev.ps1 again, start Compose and run both servers. Repeat database update after migration changes. Use Ctrl+C in each terminal and docker compose stop db to stop without deleting data.

## Checks
```powershell
dotnet build
dotnet test
npm.cmd --prefix frontend run lint
npm.cmd --prefix frontend run build
```

Tests simulate a database outage independently of Compose. Check the running page for the positive path. Local HTTP is for these anonymous probes only. Keep credentials out of Git. ConnectionStrings__Default overrides the local database settings. See [architecture](docs/architecture.md), [requirements](docs/requirements.md) and [progress](docs/progress.md).
