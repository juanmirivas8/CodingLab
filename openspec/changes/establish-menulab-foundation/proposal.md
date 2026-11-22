# Proposal

## Why

We want an ecosystem (.NET backend + Angular frontend) where food-service businesses — from a single bar to a multi-brand restaurant group — publish and manage their menus, and where their guests interact with those menus under rules each business controls. Before any menu feature can exist, the platform needs a shared vocabulary, an agreed architecture, and the foundation every later feature depends on: who the tenants are, how people sign in, who may do what, and how "what guests can or cannot do" is configured and inherited.

## What Changes

- **Vision & architecture baseline**: a glossary of business terms (Organization, Brand, Location, Guest, Guest capability, Service channel, Daypart, Menu governance…) and the recorded technical decisions (modular monolith, SQL Server with the schema owned by an SDK-style SQL database project — database-first, no EF Core migrations — ASP.NET Core Identity, single Angular app with SSR guest area, Podman-based local environment).
- **New lab `MenuLab/`**: independent folder with its own .NET 10 solution, Angular workspace, `CLAUDE.md`, and Podman Compose file. No dependency on other labs.
- **Business hierarchy**: Organization (the tenant) → Brand → Location. A single restaurant is one of each, created automatically. Every Location carries its locale settings (default language, supported languages, currency, time zone, tax display mode).
- **Tenant isolation**: one shared SQL Server database; every tenant-owned row carries an `OrganizationId` and is filtered automatically.
- **Self-service onboarding**: a restaurant owner signs up and gets an Organization, a default Brand and Location, and the Org Owner role. A Platform Admin can suspend an Organization.
- **Staff sign-in**: email + password (with optional authenticator-app 2FA), Google, Microsoft, and passkeys.
- **Guest sign-in**: anonymous QR session (per Location or per table), social login (Google, Facebook, Apple), email + password, and upgrading an anonymous session to an account.
- **Staff roles**: fixed roles assigned at a scope — Platform Admin, Org Owner, Org Admin, Brand Manager, Location Manager, Staff.
- **Guest capabilities & governance**: a fixed catalog of named guest capabilities (including which guest login methods are allowed), switched on/off at Organization, Brand, or Location level, with higher levels able to lock a setting so lower levels cannot override it.
- **Observability from day one**: OpenTelemetry traces, metrics and structured logs from the guest's browser, the web server and the API, correlated end to end, tagged with tenant context, free of personal data, and viewed locally in the Aspire dashboard.

Out of scope for this change: menu content (categories, items, prices, modifiers), ordering, payments, franchising (one Organization operating another's Brand), guest loyalty features, cloud deployment.

## Capabilities

### New Capabilities
- `platform/organization-structure`: Organization → Brand → Location hierarchy, Location locale settings, tenant data isolation, Organization suspension.
- `platform/organization-onboarding`: self-service sign-up that provisions an Organization with default Brand and Location and assigns the Org Owner.
- `identity/staff-authentication`: how staff accounts are created and sign in (email + password, 2FA, Google, Microsoft, passkeys) and how they are invited.
- `identity/guest-authentication`: anonymous QR sessions, guest social and email + password sign-in, and upgrading an anonymous session to an account.
- `access/staff-roles`: fixed staff roles, the scope each is assigned at, and what each role may manage.
- `governance/guest-capabilities`: the guest capability catalog, per-level settings, locking, and resolution of the effective setting for a Location.
- `platform/observability`: end-to-end tracing, tenant context on telemetry, no personal data, correlated logs, domain metrics, browser error reporting, and telemetry that never affects the service.

### Modified Capabilities
- None (no existing specs).

## Impact

- New top-level folder `MenuLab/` (backend solution, Angular app, compose file, docs). No changes to `AngularLab/`, `DotNetLab/`, `TypeScriptLab/`, or `Course/`.
- Root `CLAUDE.md` repository layout gains a `MenuLab/` entry.
- New local dependencies (all free): SQL Server Developer edition container, Mailpit container, Aspire dashboard container, Podman Compose.
- New packages: OpenTelemetry for .NET (API), the OpenTelemetry Node SDK (SSR server) and the OpenTelemetry web SDK (browser).
- Containerfiles for the API and the Angular SSR server, plus an optional `app` compose profile (with a one-off schema-deploy container) that runs the whole stack locally as containers. Production/cloud deployment stays out of scope.
- New local tool: SqlPackage (`microsoft.sqlpackage` dotnet tool) to publish the database project's dacpac.
- External OAuth apps (Google, Microsoft, Facebook: free; Apple: paid developer account) are optional — each provider is enabled only when its credentials exist in .NET User Secrets.
- Port planning needed: `8080` is already used by DotNetLab API and TypeScriptLab; MenuLab uses its own port range.
