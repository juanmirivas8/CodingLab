# MenuLab — guidance

Multi-tenant menu platform for food-service businesses: a .NET 10 modular-monolith API (`backend/`) and one Angular SSR app (`web/`).
Independent lab: never reference code from `DotNetLab/`, `AngularLab/` or other labs. Vocabulary: [docs/glossary.md](docs/glossary.md).
Behaviour contracts live in `openspec/` at the repository root (change `establish-menulab-foundation`).

## Ports

| Service | Host port | Notes |
| --- | --- | --- |
| SQL Server (compose `sqlserver`) | 14330 | Developer edition, user `sa`, database `MenuLab` |
| API (`MenuLab.Api`) | 5280 | `http://localhost:5280`, health at `/health` |
| Web (Angular SSR / dev server) | 4280 | `http://localhost:4280`, proxies `/api/**` to 5280 |
| Mailpit UI | 8025 | `http://localhost:8025` — every email the API sends |
| Mailpit SMTP | 1025 | used by the API's `IEmailSender` |
| Aspire dashboard UI | 18890 | `http://localhost:18890` (container 18888) |
| Aspire OTLP gRPC | 18891 | API exporter (container 18889) |
| Aspire OTLP HTTP | 18892 | web server exporter and browser relay target (container 18890) |

### Telemetry settings per mode

| Setting | Host workflow | `app` profile |
| --- | --- | --- |
| API `OTEL_EXPORTER_OTLP_ENDPOINT` (gRPC) | `http://localhost:18891` (`appsettings.Development.json`) | `http://aspire-dashboard:18889` |
| Web server `OTEL_EXPORTER_OTLP_ENDPOINT` (OTLP/HTTP) | `http://localhost:18892` | `http://aspire-dashboard:18890` |
| Web `MENULAB_OTLP_RELAY_TARGET` (browser telemetry) | `http://localhost:18892` | `http://aspire-dashboard:18890` |
| Web `MENULAB_PUBLIC_ORIGIN` (relay origin check) | `http://localhost:4280` | `http://localhost:4280` |

The web server exports over OTLP/HTTP, not gRPC: the gRPC exporter cannot be bundled into the Angular SSR ES-module output.
Without an endpoint, nothing is exported. With the dashboard stopped, telemetry is dropped and requests are unaffected.

Ports 1433, 4200, 5123, 8080 and 18888/18889 belong to other labs; do not reuse them.

## Commands

Local services (Podman, from the repository root):

```sh
cp MenuLab/deploy/.env.example MenuLab/deploy/.env   # first time only, then set a strong SA password
podman compose -f MenuLab/deploy/compose.yaml up -d
podman compose -f MenuLab/deploy/compose.yaml ps
podman compose -f MenuLab/deploy/compose.yaml stop     # keeps data
```

Backend (from `MenuLab/backend/`):

```sh
dotnet build MenuLab.slnx
dotnet run --project src/MenuLab.Api                  # http://localhost:5280
dotnet test --solution MenuLab.slnx                    # unit + integration tests (Microsoft Testing Platform, see global.json)
dotnet test --project tests/MenuLab.UnitTests
```

### Integration tests (Testcontainers on Podman)

`tests/MenuLab.IntegrationTests` starts one SQL Server container per run with Testcontainers and deploys the dacpac into it with DacFx before any test runs (`Infrastructure/DatabaseFixture.cs`).

- Needs the rootless Podman socket: `systemctl --user enable --now podman.socket`. When `DOCKER_HOST` is unset and `$XDG_RUNTIME_DIR/podman/podman.sock` exists, the fixture sets `DOCKER_HOST` to it and disables Ryuk (`TESTCONTAINERS_RYUK_DISABLED=true`), which rootless Podman cannot run.
- Fallback without the socket: point the tests at another SQL Server, e.g. the compose one with a separate database:
  `MENULAB_TEST_CONNECTION_STRING="Server=localhost,14330;Database=MenuLab_Tests;User Id=sa;Password=...;TrustServerCertificate=True" dotnet test --project tests/MenuLab.IntegrationTests`
- Tests share one database per run; each test creates its own Organizations/users with fresh IDs instead of relying on clean tables.

### Database schema (SQL project, no EF migrations)

`src/MenuLab.Database` (`Microsoft.Build.Sql`) owns every table, one folder per schema (`tenancy/`, `identity/`, `governance/`).
`dotnet build` produces `src/MenuLab.Database/bin/Debug/MenuLab.Database.dacpac`.

- Development on the host: the API publishes the dacpac at start-up through DacFx (`Database:DeployDacpacOnStartup=true` in `appsettings.Development.json`).
- Explicit publish with SqlPackage (local dotnet tool, from `MenuLab/backend/`):

```sh
dotnet tool restore
dotnet sqlpackage /Action:Publish \
  /SourceFile:src/MenuLab.Database/bin/Debug/MenuLab.Database.dacpac \
  /Profile:src/MenuLab.Database/MenuLab.Local.publish.xml \
  /TargetConnectionString:"<connection string from user secrets>"
# Preview the changes instead: /Action:DeployReport /OutputPath:report.xml
```

The publish profile sets `BlockOnPossibleDataLoss=True` and `DropObjectsNotInSource=False`; do destructive changes deliberately with a pre-deployment script.

Web (from `MenuLab/web/`):

```sh
npm install
npm start          # dev server on 4280 with /api proxy
npm run build
npm test
```

JetBrains IDEs (WebStorm/IntelliJ/Rider) opened on `MenuLab/web/` pick up the shared run configurations in `web/.run/`: serve (with the host-workflow telemetry env vars), debug in browser, serve + debug, test, build, and serve SSR build.

### Optional `app` profile (whole stack in containers)

```sh
podman compose -f MenuLab/deploy/compose.yaml --profile app up -d --build
podman compose -f MenuLab/deploy/compose.yaml --profile app stop api web   # back to the host workflow
```

| Service | Built from | Host port | Notes |
| --- | --- | --- | --- |
| `db-deploy` | `backend/src/MenuLab.Database/Containerfile` | — | Publishes the dacpac with SqlPackage + `MenuLab.Local.publish.xml`, then exits 0 |
| `api` | `backend/src/MenuLab.Api/Containerfile` | 5280 → 8080 | `Database__DeployDacpacOnStartup=false`; reaches `sqlserver` and `mailpit` by service name |
| `web` | `web/Containerfile` | 4280 | SSR server; `/api/**` proxied to `MENULAB_API_URL=http://api:8080` |

- The profile uses the same host ports as the host workflow: run one or the other.
- Container secrets come from `deploy/.env` (SA password, optional OAuth IDs/secrets; see `.env.example`), not from user secrets.
- podman-compose 1.5 may start `api` before `db-deploy` has finished; the API does not touch the schema at start-up, so this is harmless, but give `db-deploy` a few seconds before exercising endpoints.

## Podman notes

- Images use fully-qualified names (`mcr.microsoft.com/...`, `docker.io/...`): Podman does not assume Docker Hub.
- The SQL data lives in the named volume `menulab-sqldata`. Never run `podman compose down -v` or remove volumes unless the user asks.
- `podman compose` delegates to `podman-compose` on this machine.

## Secrets

- Compose secrets (SA password, OAuth secrets for containers) go in `deploy/.env` (gitignored); `deploy/.env.example` lists every key with placeholder values.
- API secrets (connection string password, OAuth client IDs/secrets) go in .NET User Secrets of `MenuLab.Api`. `appsettings*.json` hold non-secret configuration only.
- Never print, copy or overwrite `deploy/.env` or user secrets.

## Conventions

- Modules (`src/Modules/*`) own their schema and tables and expose a small public interface; they never query another module's tables.
- The database schema is owned by `src/MenuLab.Database` (SQL project). Never add EF Core migrations; author tables as T-SQL there and map them with hand-written `IEntityTypeConfiguration` classes.
- IDs are `Guid.CreateVersion7()`. Tenant-owned entities implement `ITenantOwned`.
