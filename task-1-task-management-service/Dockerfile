# syntax=docker/dockerfile:1

# One file for all services. Select a service with --target or "target:" in Docker Compose.

ARG DOTNET_VERSION=8.0

# ---------- Build ----------
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION}-alpine AS restore
WORKDIR /source
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

# Copy only what decides which packages are needed, so that code changes do not trigger a new download.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY .config/ .config/
COPY src/TaskManagement.Domain/*.csproj src/TaskManagement.Domain/
COPY src/TaskManagement.Contracts/*.csproj src/TaskManagement.Contracts/
COPY src/TaskManagement.Application/*.csproj src/TaskManagement.Application/
COPY src/TaskManagement.Infrastructure/*.csproj src/TaskManagement.Infrastructure/
COPY src/TaskManagement.ServiceDefaults/*.csproj src/TaskManagement.ServiceDefaults/
COPY src/TaskManagement.Api/*.csproj src/TaskManagement.Api/
COPY src/TaskManagement.SyncListener/*.csproj src/TaskManagement.SyncListener/
COPY src/TaskManagement.QueueListener/*.csproj src/TaskManagement.QueueListener/
COPY tools/TaskManagement.DemoSeeder/*.csproj tools/TaskManagement.DemoSeeder/
RUN dotnet restore src/TaskManagement.Api \
 && dotnet restore src/TaskManagement.SyncListener \
 && dotnet restore src/TaskManagement.QueueListener \
 && dotnet restore tools/TaskManagement.DemoSeeder

FROM restore AS source
COPY src/ src/
COPY tools/ tools/

FROM source AS publish-api
RUN dotnet publish src/TaskManagement.Api -c Release --no-restore -o /app -p:UseAppHost=false

FROM source AS publish-sync-listener
RUN dotnet publish src/TaskManagement.SyncListener -c Release --no-restore -o /app -p:UseAppHost=false

FROM source AS publish-queue-listener
RUN dotnet publish src/TaskManagement.QueueListener -c Release --no-restore -o /app -p:UseAppHost=false

FROM source AS publish-demo-seeder
RUN dotnet publish tools/TaskManagement.DemoSeeder -c Release --no-restore -o /app -p:UseAppHost=false

# The bundle is a program that applies the migrations without SDK or source code.
FROM source AS publish-migrator
ARG TARGETARCH
RUN dotnet tool restore \
 && case "$TARGETARCH" in \
      amd64) rid=linux-musl-x64 ;; \
      arm64) rid=linux-musl-arm64 ;; \
      *) echo "Unsupported architecture: $TARGETARCH" >&2; exit 1 ;; \
    esac \
 && mkdir /app \
 && dotnet ef migrations bundle --project src/TaskManagement.Infrastructure --configuration Release \
      --target-runtime "$rid" --output /app/migrate

# ---------- Runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION}-alpine AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 DOTNET_EnableDiagnostics=0
# Writable folder for the optional log files. A new named volume takes over its owner.
RUN mkdir /logs && chown "$APP_UID" /logs
USER $APP_UID
EXPOSE 8080

FROM runtime AS api
COPY --from=publish-api /app .
ENTRYPOINT ["dotnet", "TaskManagement.Api.dll"]

FROM runtime AS sync-listener
COPY --from=publish-sync-listener /app .
ENTRYPOINT ["dotnet", "TaskManagement.SyncListener.dll"]

FROM runtime AS queue-listener
COPY --from=publish-queue-listener /app .
ENTRYPOINT ["dotnet", "TaskManagement.QueueListener.dll"]

FROM runtime AS migrator
COPY --from=publish-migrator /app .
ENTRYPOINT ["./migrate"]

FROM runtime AS demo-seeder
COPY --from=publish-demo-seeder /app .
ENTRYPOINT ["dotnet", "TaskManagement.DemoSeeder.dll"]
