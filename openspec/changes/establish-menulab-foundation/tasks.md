# Tasks

## 1. Lab scaffolding and local environment

- [x] 1.1 Create `MenuLab/` with `CLAUDE.md` (commands, ports 14330/5280/4280/8025/1025, Podman notes, secrets rules) and `docs/glossary.md` (glossary from design.md); add a `MenuLab/` entry to the root `CLAUDE.md` layout — verify both files render and list the ports
- [x] 1.2 Add `deploy/compose.yaml` (sqlserver with named volume, mailpit; fully-qualified images) and `deploy/.env.example`; gitignore `deploy/.env` — verify `podman compose -f MenuLab/deploy/compose.yaml up -d` starts both and Mailpit UI answers on http://localhost:8025
- [x] 1.3 Create `backend/MenuLab.slnx` with `MenuLab.Api`, `MenuLab.SharedKernel`, the three module projects, `MenuLab.Database` and two test projects (D1); `/health` endpoint with SQL Server check — verify `dotnet build` succeeds (including the dacpac) and `GET /health` returns Healthy against the compose database
- [x] 1.4 Create the Angular workspace `web/` (`menulab-web`, SSR, zoneless) with `admin/`, `guest/`, `public/`, `shared/` lazy areas, per-route render modes (D7) and `/api` proxy to port 5280 — verify `npm run build` and `npm test` pass and `/v/demo` is server-rendered (HTML contains the page text before JS runs)
- [x] 1.5 Create the `MenuLab.Database` SQL project (`Microsoft.Build.Sql`) with `tenancy`, `identity`, `governance` schemas and `MenuLab.Local.publish.xml` (`BlockOnPossibleDataLoss=True`, `DropObjectsNotInSource=False`); Development-only dacpac deploy at API start-up via DacFx; document the SqlPackage publish command in `MenuLab/CLAUDE.md`. Every later task that adds a table authors it here — never via EF migrations — verify `sqlpackage /Action:Publish` to the compose database succeeds and a second publish makes no changes
- [x] 1.6 Add the optional `app` compose profile (D10): `db-deploy` (SqlPackage, publishes the dacpac once and exits), `api` from `backend/src/MenuLab.Api/Containerfile` (multi-stage, skips start-up dacpac deploy via config flag), `web` from `web/Containerfile` (Angular SSR server, `/api` proxy target from an environment variable); container secrets in `deploy/.env` with entries in `.env.example`; document the profile in `MenuLab/CLAUDE.md` — verify `podman compose -f MenuLab/deploy/compose.yaml --profile app up -d --build` brings all services up, `db-deploy` exits 0, `GET http://localhost:5280/health` is Healthy and `http://localhost:4280/v/demo` is server-rendered

## 2. Shared kernel and tenant isolation

- [x] 2.1 Implement `ITenantOwned`, `ITenantContext`, GUID v7 ID generation, validation/result types and audit abstraction in `MenuLab.SharedKernel` — verify unit tests for ID ordering and validation helpers pass
- [x] 2.2 Implement EF Core global tenant query filter convention and the `SaveChanges` tenant-stamping/guard interceptor — verify integration test: write with mismatched `OrganizationId` is rejected
- [x] 2.3 Configure Testcontainers for SQL Server via the Podman socket with connection-string fallback, deploying the dacpac via DacFx before tests run, documented in `MenuLab/CLAUDE.md` — verify `dotnet test tests/MenuLab.IntegrationTests` runs a smoke test green
- [x] 2.4 Schema-drift integration test: for every module `DbContext`, each mapped table and column (name, type, nullability) exists in the deployed dacpac schema — verify it fails when a mapped column is removed from the SQL project

## 3. Tenancy module (organization-structure)

- [x] 3.1 Model Organization, Brand (with locale defaults), Location (type, slug, locale settings, active flag), Table; tables authored in the SQL project `tenancy` schema plus hand-written EF configurations — verify the dacpac publishes to a clean database and the drift test passes
- [x] 3.2 Implement locale validation (BCP 47, ISO 4217, IANA, default ∈ supported) and Brand→Location default copy on creation — verify unit tests cover each invalid case from the spec
- [x] 3.3 Back-office endpoints under `/api/orgs/{orgId}/` for brands, locations, tables (create, edit, deactivate/reactivate, unique slug and table label) — verify integration tests for each organization-structure scenario, including cross-tenant read returns 404 and cross-tenant write changes nothing
- [x] 3.4 Organization suspension/reinstatement (Platform Admin service bypassing filters, recorded who/when) and guest-reachability check (suspended org, inactive brand/location) — verify integration tests for the suspension and deactivation scenarios

## 4. Identity module (staff-authentication, guest-authentication)

- [x] 4.1 Author the Identity store tables for both user types (users, claims, logins, tokens, passkeys) in the SQL project `identity` schema and map them in EF; register `StaffUser` and `GuestUser` with separate Identity stores, sign-in managers and cookie schemes; antiforgery with `XSRF-TOKEN` convention; SMTP `IEmailSender` to Mailpit — verify integration test that a guest cookie gives no access to `/api/orgs/**` even with a shared email
- [x] 4.2 Staff email + password: sign-in, lockout (5/15 min), password reset, non-enumerating responses — verify integration tests for each scenario and that the reset email arrives in Mailpit
- [x] 4.3 Staff TOTP 2FA with recovery codes — verify integration test that sign-in requires a valid code once enabled
- [x] 4.4 Configuration-gated external providers (Google, Microsoft for staff; Google, Facebook, Apple for guests) and `GET /api/auth/providers` — verify tests that an unconfigured provider is neither registered nor listed, and an unlinked staff external login gets no access
- [x] 4.5 Staff passkeys: register, list, remove, sign in — verify integration test of the register/sign-in/remove flow (or record the blocker per design risk and continue)
- [x] 4.6 Staff invitations (role + scope, 7-day single use, new and existing accounts) — verify integration tests for accept-new, accept-existing and expired scenarios
- [x] 4.7 Anonymous guest sessions (D5): creation from Location/table QR address, 4-hour idle expiry, per-Location binding, refusal for unavailable Locations — verify integration tests for each scenario
- [x] 4.8 Guest email + password registration with verification, password reset, social sign-in account creation, session upgrade keeping Location/table, sign-out and account deletion — verify integration tests for each guest-authentication scenario
- [x] 4.9 Suspended-organization staff sign-in refusal — verify integration test

## 5. Staff roles and authorization (staff-roles)

- [x] 5.1 `RoleAssignment` model with level/scope validation and "at least one Org Owner" invariant — verify unit and integration tests for wrong-level assignment and last-owner removal
- [x] 5.2 Static role→permission matrix and resource-based authorization handler resolving scope ancestors — verify unit tests covering every role × action pair in the spec
- [x] 5.3 Organization selection for multi-organization staff and Platform Admin limits — verify integration tests for "staff in two organizations" and "Platform Admin edits location" refused

## 6. Organization onboarding (organization-onboarding)

- [x] 6.1 `POST /api/signup` creating Organization, Brand, Location, owner StaffUser and Org Owner assignment in one transaction, with single-venue shortcut — verify integration tests for success, shortcut, invalid data and atomic failure
- [x] 6.2 Owner email verification gating guest reachability, with Google/Microsoft verified-email shortcut — verify integration tests for unverified/verified scenarios

## 7. Governance module (guest-capabilities)

- [x] 7.1 Capability catalog (initial six entries, `Kind` for login methods) and `CapabilitySetting` + audit tables authored in the SQL project `governance` schema, with the lock-level check constraint — verify the dacpac publishes, the drift test passes and catalog unit test lists exactly the spec's entries
- [x] 7.2 Pure resolution function and per-Location batch resolver returning value, source level and lock owner — verify unit-test matrix covering every resolution scenario in the spec
- [x] 7.3 Settings endpoints per level (set on/off/inherit, lock/unlock at Org/Brand only), "always a way in" check across affected Locations, audit entry in same transaction — verify integration tests for locking, kept-but-overridden lower settings, last-entry-method rejection and audit entry
- [x] 7.4 Wire guest login-method capabilities into guest authentication (hide/refuse disallowed methods, require sign-in when anonymous access is off) — verify integration tests for "Location requires an account" and "Provider not allowed at location"
- [x] 7.5 Default settings for new Organizations (nothing set, nothing locked) — verify onboarding integration test asserts effective values equal platform defaults

## 8. Angular app

- [x] 8.1 Public area: landing and sign-up form (single-venue shortcut, field-level errors) — verify component tests and manual sign-up through the UI creates an Organization
- [x] 8.2 Staff sign-in UI: password, 2FA step, Google/Microsoft buttons from `/api/auth/providers`, passkey sign-in, password reset; admin route guard — verify component/guard tests and manual sign-in
- [x] 8.3 Back office: organization switcher, brands/locations/tables CRUD, staff invitations, passkey management — verify component tests and manual walkthrough as Org Owner and as Location Manager
- [x] 8.4 Guest capabilities page showing effective value, source level and lock, with edit controls disabled when locked — verify component tests for locked/unlocked rendering
- [x] 8.5 Guest area (SSR): Location/table entry page, unavailable page, sign-in options filtered by effective capabilities, session upgrade — verify SSR output contains Location name and component tests for filtered options
- [x] 8.6 Platform Admin page: organization list with suspend/reinstate — verify component test and manual suspension blocks guest page

## 9. Observability (platform/observability)

- [x] 9.1 Add the `aspire-dashboard` service to the base set of `deploy/compose.yaml` (host 18890/18891/18892 → container 18888/18889/18890, unsecured local auth) and the telemetry settings from the D10 table (`OTEL_EXPORTER_OTLP_ENDPOINT`, `MENULAB_OTLP_RELAY_TARGET`) for both the host workflow and the `api`/`web` services of the `app` profile; record ports and the mapping in `MenuLab/CLAUDE.md` — verify the dashboard UI answers on http://localhost:18890 in both modes, and (once 9.2–9.4 are done) that under `podman compose --profile app up` one guest page load shows browser → web → api → SQL as a single trace in the dashboard
- [x] 9.2 API: `AddMenuLabObservability()` in `MenuLab.SharedKernel` (tracing, metrics, OTLP logs, health-check filter), tenant/audience enricher, `MenuLab` meter with the spec's domain counters wired into sign-in, guest-session, capability-change and "way in" rejection paths, deny-list processor — verify integration tests with an in-memory exporter for each domain metric and tenant attribute
- [x] 9.3 SSR server: Node OpenTelemetry SDK with auto-instrumentation started before bootstrap, `traceparent` propagated on the `/api` proxy and injected into rendered HTML, `/otlp/v1/*` relay with origin check and size limit, deny-list processor — verify tests for relay acceptance, oversized rejection and cross-origin rejection, and that an SSR page request appears with its API child span in the dashboard
- [x] 9.4 Browser: lazily loaded OpenTelemetry web SDK (document-load, fetch, unhandled errors via Angular `ErrorHandler`) exporting to `/otlp/v1/*`, `traceparent` only on same-origin `/api` calls — verify component/unit tests and that a guest page load shows browser → SSR → API → SQL in one trace
- [x] 9.5 No-PII and resilience checks — verify integration test that no span, log or metric contains the test user's email, cookie or token values, and that with the dashboard stopped all guest and back-office flows still succeed

## 10. End-to-end verification

- [ ] 10.1 Run the full local flow on Podman: compose up, API, web; sign up an Organization, verify email in Mailpit, add a Brand-level lock, open a table QR address as a guest, confirm behaviour matches specs; inspect the guest page-load trace, the sign-in metrics and the correlated logs in the Aspire dashboard; repeat the walkthrough with the `app` profile (everything in containers) — record the steps for both modes in `MenuLab/README.md`
- [x] 10.2 Run `dotnet test`, `npm test`, `npm run build` and `openspec validate establish-menulab-foundation --strict` — all green

## Workflow follow-up

- Next change: high-level restaurant-side features (menu catalog and menu governance).
- Then: high-level guest-side features (browse, call staff, order, pay) as guest capabilities.
- Archive this change after implementation is reviewed.
