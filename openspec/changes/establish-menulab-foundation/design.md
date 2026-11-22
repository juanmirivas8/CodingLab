# Design

## Context

Greenfield. See `proposal.md` (Why / What Changes) for motivation and scope, and `specs/` for the behaviour contract. Constraints that shape the approach:

- Lives in a new, independent `MenuLab/` folder of the CodingLab playground: no references to `DotNetLab/` or `AngularLab/` code.
- Stack baseline already used in the repo: .NET 10, EF Core, SQL Server, SDK-style SQL database projects (`Microsoft.Build.Sql`, as in `DotNetLab.Database`); Angular 22 with TypeScript 6.
- Everything must run locally and for free with **Podman** (`podman compose`). Paid services (Apple sign-in) are built but stay disabled until credentials exist.
- Ports already taken on this machine: 1433, 5672, 15672, 8080, 10000–10002, 18888–18889, 3000, 11434, 4200 (AngularLab), 5123/7256 (DotNetLab API).

### Glossary (vision vocabulary used across specs, code and UI)

| Term | Meaning |
|---|---|
| Platform | The MenuLab product as a whole, operated by us. |
| Organization | The legal business holding the account; the **tenant**. A single owner or a restaurant group. |
| Brand (concept) | A named restaurant identity owned by an Organization, e.g. "Pizza Roma". |
| Location (outlet, site) | One physical place serving food: restaurant, bar, café, food truck, kiosk. |
| Chain | A Brand with several Locations. |
| Table | An optional seating spot in a Location with its own QR code. |
| Staff | People working for an Organization; use the **back office** (restaurant side). |
| Guest | A customer using a Location's **guest pages** (client side). |
| Guest capability | A named thing guests may or may not do at a Location. |
| Menu governance | Rules by which a higher level (Organization, Brand) decides what lower levels may change; implemented by **locks**. |
| Effective value | The value actually applied at a Location after inheritance and locks. |
| Service channel | How food reaches the guest: dine-in, takeaway, delivery (future). |
| Daypart (service period) | A time window such as breakfast or happy hour (future). |
| Tax-inclusive / tax-exclusive | Whether shown prices include tax (EU VAT style) or tax is added later (US sales-tax style). |
| Franchisor / franchisee | Brand owner vs. separate business operating it — **out of scope**. |

### Product roadmap (vision, not part of this change)

1. **Foundation** (this change).
2. **Restaurant side, high level**: menu catalog (categories, items, modifiers, allergens, translations, prices per Location, availability by channel/daypart), menu governance on items and prices.
3. **Guest side, high level**: browse menu, call staff, request bill, order, pay — each gated by a guest capability.
4. Later: kitchen display, payments provider, loyalty, analytics, cloud hosting.

## Goals / Non-Goals

**Goals:**
- A runnable skeleton where every later feature has an obvious home (module, route area, table schema).
- Correct-by-construction tenant isolation and scoped authorization, covered by automated tests.
- A capability/governance engine generic enough that later features only add catalog entries.

**Non-Goals:**
- Back-office UI polish; plain, accessible forms are enough.
- Translating the application UI itself (labels, buttons): English only for now. Translation of *menu content* is designed in the next change.
- Narrowing capabilities by service channel or daypart (the data model leaves room; behaviour comes later).
- Production or cloud deployment, CI pipelines. (Running the whole stack as local containers *is* in scope, via the optional `app` profile in D10.)
- Persistent telemetry storage, dashboards-as-code and alerting (D12 keeps the backend swappable so these can come later by configuration).

## Decisions

### D1. Folder layout
```
MenuLab/
  CLAUDE.md                      lab guidance (commands, ports, conventions)
  docs/glossary.md               the glossary above, kept current
  backend/
    MenuLab.slnx
    src/MenuLab.Api/             ASP.NET Core host: Minimal API endpoints, auth wiring, composition
    src/MenuLab.SharedKernel/    tenant context, IDs, result/validation types, audit abstractions
    src/MenuLab.Database/        SQL database project (.sqlproj): schema source of truth, one folder per
                                 schema (tenancy/, identity/, governance/), MenuLab.Local.publish.xml
    src/Modules/MenuLab.Tenancy/     organizations, brands, locations, tables, onboarding
    src/Modules/MenuLab.Identity/    staff & guest accounts, guest sessions, role assignments
    src/Modules/MenuLab.Governance/  capability catalog, settings, resolution, audit
    tests/MenuLab.UnitTests/
    tests/MenuLab.IntegrationTests/
  web/                           Angular workspace, single app "menulab-web" (SSR)
  deploy/compose.yaml, deploy/.env.example
  backend/src/MenuLab.Api/Containerfile, web/Containerfile   images for the optional `app` profile (D10)
```
*Why modular monolith*: one process and one database keep local runs simple, while module boundaries (each module owns its tables and exposes a small public interface) prevent the "big ball of mud" and allow extraction later. *Alternatives*: Clean Architecture layering (more ceremony per feature), microservices (operational overhead with no current benefit).

### D2. Persistence: database-first with a SQL database project, one schema per module
- **Schema source of truth**: `MenuLab.Database`, an SDK-style SQL project (`Microsoft.Build.Sql`, latest stable SDK pinned). Every table, key, index and check constraint — including the ASP.NET Core Identity store tables for both user types — is authored there as T-SQL, one folder per schema (`tenancy`, `identity`, `governance`). `dotnet build` produces a dacpac.
- **EF Core for data access only**: one `DbContext` per module mapped to its own schema with hand-written `IEntityTypeConfiguration` classes. No `Migrations/` folders and no `dotnet ef migrations` anywhere in the lab.
- **Drift guard**: an integration test deploys the dacpac and checks every EF-mapped table and column (name, type, nullability) exists in the database, so a mapping that disagrees with the SQL project fails CI-style locally.
- Modules never query another module's tables; they call its public service interface. IDs are `Guid` version 7 (`Guid.CreateVersion7()`) — sortable, safe to generate in the app, not guessable like integers.
*Alternatives*: EF Core Code First migrations — rejected: the schema should be explicit, reviewable SQL owned by a database project. Scaffolding EF entities from the database — rejected: awkward with per-module contexts and two Identity user types. Single shared `DbContext` — simpler joins but blurs module ownership.

### D3. Tenant isolation
- Every tenant-owned entity implements `ITenantOwned { OrganizationId }`.
- An `ITenantContext` (scoped per request) holds the current `OrganizationId`. Back-office routes carry it explicitly: `/api/orgs/{orgId}/...`; middleware verifies the signed-in staff member holds a role in that Organization (else 404, matching the "as if it does not exist" scenario). Guest routes resolve it from the Location slug: `/api/guest/{locationSlug}/...`.
- EF Core global query filters on `OrganizationId` for every `ITenantOwned` entity, plus a `SaveChanges` interceptor that stamps `OrganizationId` on insert and rejects writes whose `OrganizationId` differs from the context.
- Platform-admin operations use an explicit, narrowly-named service that bypasses filters (`IgnoreQueryFilters`) only for the Organization list and suspension.
*Alternatives*: schema- or database-per-tenant (rejected by user for cost/complexity).

### D4. Identity: ASP.NET Core Identity with two user types
- Two Identity user types, `StaffUser` and `GuestUser`, each registered with `AddIdentityCore<T>()` + its own `SignInManager<T>`, stored in separate tables. This makes the audience split in the spec structural rather than a flag that could be forgotten, and allows the same email in both audiences.
- **Cookies, not tokens**: the Angular app and API are served same-origin (D7), so HttpOnly, `SameSite=Lax`, `Secure` cookies are the simplest safe choice and work during SSR. Separate cookies/schemes: `menulab.staff` and `menulab.guest`. CSRF protection via ASP.NET Core antiforgery using Angular's built-in `XSRF-TOKEN` cookie / `X-XSRF-TOKEN` header convention.
- Staff: password (min length 12, lockout 5 attempts / 15 min), TOTP 2FA with recovery codes, passkeys (built into .NET 10 Identity), external logins Google + Microsoft.
- Guests: password, external logins Google + Facebook + Apple (Apple via the `AspNet.Security.OAuth.Apple` package).
- Each external provider is registered **only when its client ID/secret exist in configuration** (User Secrets locally); the API exposes which providers are configured so the UI can hide the rest.
- Email (verification, reset, invitations) via an `IEmailSender` using SMTP → **Mailpit** locally.
*Alternatives*: Keycloak (extra server to run and theme), hosted CIAM (vendor dependency) — both rejected by user. JWT bearer tokens — rejected: token storage in browser is riskier and SSR forwarding is clumsier than cookies.

### D5. Anonymous guest sessions
Not an Identity user. A `GuestSession` row (Id, LocationId, TableId?, GuestUserId?, CreatedAt, LastSeenAt) referenced from a signed, HttpOnly cookie per Location (`menulab.gs.{locationId}` or a single cookie holding a small per-Location map). Sliding 4-hour idle expiry checked server-side. Upgrade = setting `GuestUserId` on the existing session, so Location/table context survives.

### D6. Staff roles: custom scoped assignments, not Identity roles
ASP.NET Identity roles are global strings and cannot express "Location Manager *of Location X*". A `RoleAssignment` table (StaffUserId, Role, ScopeType, ScopeId, OrganizationId) is the single source of truth. Authorization uses ASP.NET Core resource-based authorization: a handler receives the target scope (Organization/Brand/Location), loads the user's assignments and the target's ancestors, and checks the role→permission matrix from the `access/staff-roles` spec, kept as one static table in code. Platform Admin is a role with platform scope (ScopeId null, OrganizationId null).

### D7. Frontend: one Angular app, two areas, hybrid rendering
- Angular 22, standalone components, signals, zoneless change detection, SSR enabled at creation (`ng new --ssr`).
- Route areas with per-route render modes (`app.routes.server.ts`): `/admin/**` → `RenderMode.Client` (back office, behind staff auth); `/v/:locationSlug/**` and `/v/:locationSlug/t/:tableLabel` → `RenderMode.Server` (guest pages, fast first paint from QR scan); `/` and `/signup` → `RenderMode.Prerender`/Server.
- **Same origin**: the Angular SSR Node server proxies `/api/**` to the .NET API (dev: Angular dev-server proxy config). During SSR, guest-page data requests are made server-side with the incoming cookie forwarded.
- Lazy-loaded feature folders: `admin/`, `guest/`, `public/` (landing, sign-up), `shared/`.
*Alternative*: two apps (user chose one app with two areas).

### D8. Guest capability engine
- **Catalog in code**: a static list of `CapabilityDefinition(Key, Description, PlatformDefault, Kind)` where `Kind` marks login-method capabilities (needed for the "always a way in" rule and for "configured on platform" checks). Adding a capability = adding a catalog entry; no schema change.
- **Storage**: `CapabilitySetting(OrganizationId, ScopeType, ScopeId, CapabilityKey, Value [On|Off], IsLocked)`; absence of a row = inherit. Locking allowed only at Organization/Brand scope (enforced in the service and by a check constraint in the SQL project).
- **Resolution**: a pure function `Resolve(catalogEntry, orgSetting?, brandSetting?, locationSetting?) → (Value, SourceLevel, LockedBy?)` implementing the order in the spec. Pure ⇒ exhaustively unit-tested. A batch variant resolves all capabilities for one Location in a single query (three scopes).
- **Always a way in**: on every write, recompute effective login capabilities for each affected active Location (one Location, all Locations of a Brand, or all of an Organization) and reject the write if any has none.
- Columns reserved for later narrowing (`Channel`, `DaypartId`) are **not** added now; they will be added by the change that introduces channels/dayparts, as a non-breaking extension of the resolution key.
- **Audit**: `CapabilityAuditEntry` written in the same transaction as the setting change.

### D9. Locale data
Languages as BCP 47 tags (`es`, `es-ES`, `en`), currency as ISO 4217 code validated against .NET's `RegionInfo` data, time zones as IANA IDs validated with `TimeZoneInfo.TryFindSystemTimeZoneById` (works with IANA IDs on Linux and on Windows with ICU). Defaults live on Brand and are copied to a Location at creation (spec: inherited on creation, not live-linked).

### D10. Local environment with Podman
`deploy/compose.yaml`, run with `podman compose`:

| Service | Image | Host port |
|---|---|---|
| sqlserver | `mcr.microsoft.com/mssql/server:2022-latest` (Developer edition, free for dev) | 14330 |
| mailpit | `axllent/mailpit` | 8025 (UI), 1025 (SMTP) |
| aspire-dashboard | `mcr.microsoft.com/dotnet/aspire-dashboard` (pinned major) | 18890 (UI), 18891 (OTLP gRPC), 18892 (OTLP HTTP) — DotNetLab already uses 18888/18889 |

Named volume for SQL data (never removed by scripts). By default, API and web run on the host during development: API `http://localhost:5280`, web `http://localhost:4280`.

**Optional `app` profile** (`podman compose --profile app up`) runs the whole stack as containers, for an end-to-end local run without the .NET SDK or Node on the host workflow:

| Service | Built from | Host port | Notes |
|---|---|---|---|
| db-deploy | small image with the `microsoft.sqlpackage` tool + the built dacpac | — | Publishes the dacpac with `MenuLab.Local.publish.xml` once, then exits; waits for sqlserver to be healthy |
| api | `backend/src/MenuLab.Api/Containerfile` (multi-stage: .NET 10 SDK build → ASP.NET runtime image) | 5280 | Starts after db-deploy completes successfully; skips the start-up dacpac deploy (configuration flag); connects to `sqlserver` and `mailpit` by service name |
| web | `web/Containerfile` (multi-stage: Node build → Node runtime running the Angular SSR server) | 4280 | Proxies `/api/**` to `http://api:8080` inside the network; the target API URL comes from an environment variable so host and container runs share one code path |

The `aspire-dashboard` service is in the base set (no profile), so it runs in both modes. Its container ports are 18888 (UI), 18889 (OTLP gRPC) and 18890 (OTLP HTTP), published on the host as 18890, 18891 and 18892 respectively — note the host UI port 18890 is *not* the container's OTLP HTTP port. Telemetry targets per mode:

| Setting | Host workflow | `app` profile |
|---|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` (api, web server, gRPC) | `http://localhost:18891` | `http://aspire-dashboard:18889` |
| `MENULAB_OTLP_RELAY_TARGET` (web relay for browser telemetry, OTLP HTTP) | `http://localhost:18892` | `http://aspire-dashboard:18890` |
| Dashboard UI for the developer | `http://localhost:18890` | `http://localhost:18890` |

The profile uses the same host ports as the host workflow, so you run one or the other, not both. Secrets for the containers come from `deploy/.env` (gitignored) instead of .NET User Secrets. *Why a separate db-deploy step*: schema publishing is a one-off operation; keeping it out of the API container's start-up avoids races when the API restarts and mirrors how a real deployment would run it. *Alternative*: keep the start-up DacFx deploy inside the API container — fewer moving parts, but couples app start to schema changes.

SA password and OAuth secrets: `.env` (gitignored, with `.env.example`) for compose, .NET User Secrets for the API. Images use fully-qualified names (`docker.io/...`, `mcr.microsoft.com/...`) because Podman does not assume Docker Hub.

### D11. Testing
- Unit tests (xUnit): capability resolution matrix, role→permission matrix, locale validation.
- Integration tests (xUnit + `Microsoft.AspNetCore.Mvc.Testing` + Testcontainers for SQL Server via the Podman socket; the dacpac is deployed into the container with the `Microsoft.SqlServer.DacFx` package before tests run): schema drift (D2), tenant isolation (cross-tenant read/write), onboarding atomicity, lockout, scoped authorization, lock behaviour, "always a way in".
- Angular: the workspace's default unit-test runner for the capability page and auth guards.
- Observability (D12): integration tests with an in-memory OpenTelemetry exporter assert that sign-in failures, lockouts and capability changes emit the expected metrics and spans with tenant attributes, and that no recorded attribute or log field contains the test user's email, cookie values or tokens; a test for the web server relay checks the size limit and origin check.

### D12. Observability
- **Contract = OpenTelemetry over OTLP.** All components export traces, metrics and logs via OTLP; the viewer is replaceable by configuration (`OTEL_EXPORTER_OTLP_ENDPOINT`, `OTEL_SERVICE_NAME`, `OTEL_RESOURCE_ATTRIBUTES`). Service names: `menulab-api`, `menulab-web` (SSR server), `menulab-browser`.
- **Viewer: standalone Aspire dashboard** in compose (D10), in-memory, frontend and OTLP auth set to unsecured because it binds to localhost only. Same tool already used in DotNetLab.
- **API (.NET)**: one `AddMenuLabObservability()` extension in `MenuLab.SharedKernel`, modelled on Aspire's ServiceDefaults but without the AppHost: OpenTelemetry tracing (ASP.NET Core, HttpClient, SqlClient/EF Core), metrics (ASP.NET Core, runtime, plus a `MenuLab` `Meter` with the domain counters from the spec), `ILogger` → OTLP logs. A small middleware/enricher adds `menulab.organization.id`, `menulab.brand.id`, `menulab.location.id`, `menulab.audience` from `ITenantContext` and the auth scheme to the current activity and log scope. Health-check and static-file requests are filtered out of traces.
- **SSR server (Node)**: `@opentelemetry/sdk-node` with auto-instrumentations (http, express) started before the Angular server bootstraps; W3C `traceparent` is propagated on the `/api` proxy so SSR → API is one trace. The server injects the current trace context into the rendered HTML (`<meta name="traceparent">`) so the browser's document-load span joins the server trace.
- **Browser**: OpenTelemetry web SDK (document-load, fetch/XHR, unhandled-error and Angular `ErrorHandler` hook), loaded lazily after first render to keep the guest bundle's critical path small; batches sent with OTLP/HTTP JSON to same-origin `/otlp/v1/{traces,logs}`. `traceparent` is added to same-origin `/api` fetches only.
- **Relay**: the SSR server exposes `POST /otlp/v1/traces|metrics|logs`, accepts only same-origin requests (Origin check), enforces a payload limit (e.g. 256 KB) and forwards as-is to the collector's OTLP HTTP endpoint given by `MENULAB_OTLP_RELAY_TARGET` (values per mode in D10); it never blocks the response path and drops on error. This keeps the collector address out of the bundle, needs no CORS, and works unchanged under the `app` profile.
- **PII scrubbing**: no automatic capture of request/response bodies or headers; URL query strings are redacted; a processor in the API and in the web server drops attributes on a deny list (`enduser.*`, `http.request.header.*`, `client.address`, `user_agent.original` and any value matching an email pattern). People are referenced by internal GUIDs only.
- **Sampling**: always-on locally (parent-based, ratio 1.0), configurable later.
- **Resilience**: exporters use batch processors with bounded queues and short timeouts; an unreachable collector only drops telemetry.
*Alternatives*: Grafana LGTM (`grafana/otel-lgtm`) — persistent with dashboards and alerting, but heavier; a later configuration-only swap. Seq — strong for logs, weaker for traces/metrics. Aspire AppHost — would replace Podman Compose orchestration (D10). Direct browser → dashboard export — needs CORS, an exposed unauthenticated OTLP port, and a collector URL baked into the bundle.

## Risks / Trade-offs

- [Testcontainers with Podman needs the Podman socket and `DOCKER_HOST`/Ryuk tweaks] → document the setup in `MenuLab/CLAUDE.md`; allow integration tests to target the compose SQL Server via a connection-string override as a fallback.
- [Two Identity user types is less common; some samples assume one `IdentityUser`] → keep each registration explicit in its own extension method; integration-test both sign-in paths.
- [.NET 10 passkey APIs are new; examples are mostly Blazor] → isolate passkey endpoints behind a small staff-only endpoint group; if blocked, ship the rest and leave passkeys as the last task.
- [Global query filters can be bypassed by raw SQL or `IgnoreQueryFilters`] → ban raw SQL in module code by convention, grep check in review, and the write-side interceptor as a second guard.
- [Facebook/Apple need public HTTPS callback URLs and app review to go live] → develop with Google/Microsoft (localhost callbacks allowed); Facebook in development mode with test users; Apple left disabled until a paid account exists.
- [SSR proxying cookies adds a moving part] → one small, tested proxy setup; health endpoint check from the SSR server at start-up.
- [A dacpac publish can drop columns or tables and lose data] → the publish profile sets `BlockOnPossibleDataLoss=True` and `DropObjectsNotInSource=False`; destructive changes are done deliberately with a pre-deployment script.
- [Hand-written EF mappings can drift from the SQL project] → the schema-drift integration test (D2).
- [Container images drift from the host setup (env vars, proxy target, cookie settings behind the SSR proxy)] → one environment variable for the API URL in the web server, and the end-to-end walkthrough (task 10.1) is run under both the host workflow and the `app` profile.
- [Browser telemetry adds bundle weight to guest pages opened from a QR code] → lazy-load the web SDK after first render; keep only document-load, fetch and error instrumentations.
- [Telemetry noise (health checks, static assets, polling) hides useful traces] → filter those routes out of tracing in API and web server.
- [Personal data leaking via auto-instrumentation attributes] → deny-list processors in API and web server plus the PII integration test (D11).
- [Aspire dashboard keeps telemetry in memory only] → acceptable for local development; switch the OTLP endpoint to a persistent backend when needed.
- [Port collisions with other labs] → MenuLab uses its own range (14330, 5280, 4280, 8025/1025, 18890–18892) recorded in `MenuLab/CLAUDE.md`.

## Migration Plan

Greenfield; no data to migrate. The database schema is deployed from the `MenuLab.Database` dacpac: in Development on the host the API publishes it at start-up through DacFx (using the publish-profile settings); under the `app` compose profile the `db-deploy` container publishes it with SqlPackage and the API skips the start-up deploy; otherwise it is published explicitly with `sqlpackage /Action:Publish` and `MenuLab.Local.publish.xml`. No EF Core migrations are used. Rollback = drop the local database volume, which requires the user's explicit request.

## Open Questions

- Runtime UI translation library for the guest area (built-in Angular i18n builds one bundle per language; runtime libraries switch live). Decided when the guest-side change starts; does not affect this change.
- Cloud hosting target (Azure Container Apps vs. others) — after the guest-side change.
