# Task Management Service

An API for managing tasks. Every time a task is created, changed or deleted, two separate services are told about it and log it: one is called directly over HTTP, the other receives the event through a message queue.

## How it works

```
Client ──> Task API ──(one transaction)──> PostgreSQL: task + event
              │                                    │
              │ after saving: HTTP call            │ background process
              ▼                                    ▼
        Sync listener                     RabbitMQ ──> Queue listener
           (logs)                             │           (logs)
                                              └──> dead-letter queue
```

| | HTTP listener | Queue listener |
|---|---|---|
| When | During the user's request | Shortly after it, normally within about a second |
| If the listener is down | The request still succeeds; the listener misses the event | The event waits and is delivered later |
| Guarantee | Best effort | At least once, in order for each task |

Technology: ASP.NET Core 8, Entity Framework Core 8, PostgreSQL 17, RabbitMQ 4, OpenTelemetry with Jaeger, Docker Compose.

## Quick start

### 1. Install Docker

<details>
<summary><b>Option A: Docker Desktop</b> (Windows, macOS, Linux; free for personal use)</summary>

On Windows:

```powershell
wsl --install # only if WSL is not installed yet; then restart
winget install -e --id Docker.DockerDesktop
```

Start Docker Desktop, accept the terms and wait until it reports that the engine is running.

</details>

<details>
<summary><b>Option B: Docker Engine</b> (Linux, or Ubuntu inside WSL; open source)</summary>

On Ubuntu, following the [official instructions](https://docs.docker.com/engine/install/ubuntu/):

```bash
sudo apt update
sudo apt install ca-certificates curl
sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
sudo chmod a+r /etc/apt/keyrings/docker.asc

sudo tee /etc/apt/sources.list.d/docker.sources <<EOF
Types: deb
URIs: https://download.docker.com/linux/ubuntu
Suites: $(. /etc/os-release && echo "${UBUNTU_CODENAME:-$VERSION_CODENAME}")
Components: stable
Architectures: $(dpkg --print-architecture)
Signed-By: /etc/apt/keyrings/docker.asc
EOF

sudo apt update
sudo apt install docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo usermod -aG docker "$USER" # then sign out and in again
```

Inside WSL, run all commands below in the Ubuntu terminal. If Docker does not start by itself, run `sudo service docker start`.

</details>

Check the installation in a **new** terminal:

```bash
docker version
docker compose version
```

### 2. Create the settings file

In the project folder:

```bash
cp .env.example .env
```
or in PowerShell
```powershell
Copy-Item .env.example .env
```

Open `.env` and replace the two passwords. Generate a different one for each; the output contains only letters and digits, which are safe in connection strings:

```powershell
# PowerShell
$b = [byte[]]::new(24); [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); -join ($b | ForEach-Object { $_.ToString('x2') })
```

```bash
# Linux, macOS, WSL or Git Bash
openssl rand -hex 24
```

Do this before the first start: PostgreSQL and RabbitMQ keep the password they were first started with. The file is ignored by git.

### 3. Start

```bash
docker compose up --build -d --wait
```

The first start downloads and builds everything and takes a few minutes. When the command finishes, all services are running.

| What | Address |
|---|---|
| API with Swagger | http://localhost:8080/swagger |
| Synchronous listener with Swagger | http://localhost:8081/swagger |
| Traces (Jaeger) | http://localhost:16686 |
| RabbitMQ management | http://localhost:15672 (user and password from `.env`) |

### 4. Stop

```bash
docker compose down # keeps the data
docker compose down -v # also deletes all data
```

## Demo Mode

This starts everything and loads 15 made-up tasks through the API. It updates some of them and deletes one, so every kind of event appears.

```bash
docker compose --profile demo up --build -d
docker compose logs demo-seeder # "Demo data ready: 15 created, ..."
```

It is safe to repeat: existing demo tasks are skipped. A normal start never loads demo data.

**See the events arrive**

```bash
docker compose logs sync-listener # "Received over HTTP: ..."
docker compose logs queue-listener # "Received from queue: ..."
```

**Follow one request through all services.** Open http://localhost:16686, select the service `task-api`, and open a trace named `POST api/v1/tasks`. It contains the API, the database, the HTTP listener, the queue and the queue listener.

**Reset the demo.** This deletes all local data of this project:

```bash
docker compose --profile demo down -v
```

## API

| Request | Result |
|---|---|
| `POST /api/v1/tasks` | Creates a task. Needs the header `Idempotency-Key`. |
| `GET /api/v1/tasks/{id}` | Gets one task |
| `GET /api/v1/tasks?status=New&page=1&pageSize=20` | Gets a list, newest first. All parameters are optional; `pageSize` is at most 100. |
| `PUT /api/v1/tasks/{id}` | Replaces title, description and status |
| `DELETE /api/v1/tasks/{id}` | Deletes a task permanently |

A task has a `title` (required, up to 200 characters), a `description` (optional, up to 4,000) and a `status`: `New`, `InProgress` or `Completed`. The status can change in any direction. The service sets `createdAt`, `updatedAt` and `version`.

```bash
curl -i -X POST http://localhost:8080/api/v1/tasks \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: 5f0c7a52-6f0b-4b0e-8f43-0d6c3c1f8a11" \
  -d '{"title":"Buy milk","description":"2 litres"}'
```

```powershell
# 127.0.0.1 instead of localhost: PowerShell would first try IPv6 and wait about 20 seconds.
Invoke-RestMethod http://127.0.0.1:8080/api/v1/tasks -Method Post -ContentType application/json `
  -Headers @{ 'Idempotency-Key' = [guid]::NewGuid() } `
  -Body '{"title":"Buy milk","description":"2 litres"}'
```

### Repeating a create request safely

If a client gets no answer to a `POST`, it cannot know whether the task was created. It can send the same request again with the same `Idempotency-Key`, and no second task is created. Use a new key, such as a UUID, for every new task (16 to 128 characters).

| Situation | Response |
|---|---|
| New key | `201`, task created |
| Same key, same content | `201` with the existing task and the header `Idempotency-Replayed: true` |
| Same key, different content | `422` |
| Same key, but the task has been deleted | `410` |
| Key missing or malformed | `400` |

Keys are remembered for 7 days.

### Avoiding overwritten changes

Responses contain the version of the task in the `ETag` header, for example `"3"`. Send it back in the `If-Match` header of a `PUT` or `DELETE`. If the task has changed in the meantime, the answer is `412` and nothing is overwritten. Two writes at the same moment can lead to `409`; load the task and try again.

## Sensitive data

Users can type anything into titles and descriptions, so both are treated as sensitive. They are stored only in the `tasks` table and returned only by the API. They never appear in events, logs, traces or error messages.

Events contain identifiers, the kind of change, the status, the version, the time and the *names* of the changed fields.

## Development

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). On Windows: `winget install -e --id Microsoft.DotNet.SDK.8`. On Ubuntu: `sudo apt-get install -y dotnet-sdk-8.0`; Ubuntu 26.04 first needs `sudo add-apt-repository ppa:dotnet/backports`.

```bash
dotnet tool restore
dotnet build
dotnet test tests/TaskManagement.UnitTests # no Docker needed
dotnet test tests/TaskManagement.IntegrationTests # needs Docker; starts its own PostgreSQL and RabbitMQ
```

If you use Docker Engine inside WSL, run the integration tests inside WSL as well.

| Folder | Content |
|---|---|
| `src/TaskManagement.Domain` | The task and its rules |
| `src/TaskManagement.Application` | Use cases and the database context, independent of the web |
| `src/TaskManagement.Infrastructure` | Database connection and migrations, outbox dispatcher, RabbitMQ publisher, HTTP client |
| `src/TaskManagement.Api` | REST API |
| `src/TaskManagement.SyncListener` | HTTP listener |
| `src/TaskManagement.QueueListener` | Queue listener |
| `src/TaskManagement.Contracts` | The event, shared by the three services |
| `src/TaskManagement.ServiceDefaults` | Logging, tracing and health checks, shared by the three services |
| `tools/TaskManagement.DemoSeeder` | Demo data |
| `tests` | Unit and integration tests |

After changing the database model, add a migration. The `migrator` container applies it at the next start.

```bash
dotnet ef migrations add <Name> --project src/TaskManagement.Infrastructure --output-dir Persistence/Migrations
```

## Operation

**Settings** in `.env`: passwords, ports and `FILE_LOGGING_ENABLED`. All other settings are in the `appsettings.json` of each service and can be overridden with environment variables, for example `Outbox__BatchSize=100`.

**Logs** are written to the console as JSON with trace identifiers. `docker compose down` deletes them. Set `FILE_LOGGING_ENABLED=true` to also write rolling files to the volume `service-logs`, which survives it. To read them:

```bash
docker run --rm -v task-management_service-logs:/logs:ro alpine ls -l /logs
```

**Health:** `/health/live` shows that a service responds, `/health/ready` that it can do its work.

**Several instances:** the API can run in several instances, which share the work of sending events. Give Compose a range of free ports:

```bash
API_PORT=8090-8091 docker compose up -d --scale api=2 --scale queue-listener=2
```

```powershell
$env:API_PORT = '8090-8091'; docker compose up -d --scale api=2 --scale queue-listener=2; Remove-Item Env:API_PORT
```

Only one queue listener is active at a time, which keeps events in order. The others take over if it stops.

**Dead letters:** events that cannot be processed end up in the queue `task-events.logger.dlq`. View them in the RabbitMQ management page.

## Problems and solutions

| Problem | Solution |
|---|---|
| `port is already allocated` | Change the port in `.env` |
| `docker` is not found after the installation | Open a new terminal |
| Login fails after changing passwords in `.env` | The databases keep their first password. Change it back, or delete all data with `docker compose down -v`. |
| Requests from PowerShell take about 20 seconds | Use `127.0.0.1` instead of `localhost` |
| A service does not become healthy | `docker compose ps`, then `docker compose logs <service>` |

## Not included

These points are outside the task but will be needed for real production use:

- **Authentication and task ownership**, also between the API and the HTTP listener
- **Encrypted connections and a secret store**; here, traffic is plain HTTP and passwords are in `.env`
- **Separate database accounts** for migrations and for the running service
- **Metrics and alerts**, above all for waiting outbox events and dead letters
- **Backups** of the database, and several RabbitMQ nodes; a single node has no copy of its data
- An automated build pipeline, rate limiting, encrypted storage and a retention period for tasks
