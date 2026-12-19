FROM node:26-bookworm-slim AS ui
WORKDIR /src
COPY frontend/package*.json ./
RUN npm ci --no-audit --no-fund
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/WMBank.Api/WMBank.Api.csproj ./
RUN dotnet restore
COPY backend/WMBank.Api/ ./
RUN dotnet publish -c Release --no-restore -o /out /p:UseAppHost=false

FROM caddy:2-alpine AS gateway
RUN mkdir -p /data/caddy /config/caddy && chown -R 10001:10001 /data /config
USER 10001:10001

FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out/ ./
COPY --from=ui /src/dist/ wwwroot/
RUN mkdir -p /data/keys /data/files && chown -R app:app /data && chmod 700 /data/keys /data/files
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "WMBank.Api.dll"]
