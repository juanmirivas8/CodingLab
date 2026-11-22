# MenuLab — local walkthrough

MenuLab lets food-service businesses (from one bar to a restaurant group) manage their Locations and decide what their
guests may do there. This walkthrough runs the whole foundation locally with Podman, first with the API and the web
app on the host, then with everything in containers (`app` profile). Vocabulary: [docs/glossary.md](docs/glossary.md).
Commands, ports and conventions: [CLAUDE.md](CLAUDE.md).

| What | URL |
| --- | --- |
| Web app (landing, sign-up, back office, guest pages) | <http://localhost:4280> |
| API (health) | <http://localhost:5280/health> |
| Mailpit (all emails) | <http://localhost:8025> |
| Aspire dashboard (traces, metrics, logs) | <http://localhost:18890> |

## Mode 1 — API and web on the host

1. Start the services (SQL Server, Mailpit, Aspire dashboard), from the repository root:

   ```sh
   cp MenuLab/deploy/.env.example MenuLab/deploy/.env    # first time only; set a strong MSSQL_SA_PASSWORD
   podman compose -f MenuLab/deploy/compose.yaml up -d sqlserver mailpit aspire-dashboard
   ```

2. Give the API its connection string once (same password as `deploy/.env`):

   ```sh
   dotnet user-secrets set "ConnectionStrings:MenuLab" \
     "Server=localhost,14330;Database=MenuLab;User Id=sa;Password=<password>;TrustServerCertificate=True" \
     --project MenuLab/backend/src/MenuLab.Api
   ```

3. Run the API (it publishes the database schema at start-up in Development) and the web app:

   ```sh
   cd MenuLab/backend && dotnet run --project src/MenuLab.Api          # http://localhost:5280
   cd MenuLab/web && npm install && npm run build
   PORT=4280 MENULAB_API_URL=http://localhost:5280 \
   OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:18892 OTEL_SERVICE_NAME=menulab-web \
   MENULAB_OTLP_RELAY_TARGET=http://localhost:18892 MENULAB_PUBLIC_ORIGIN=http://localhost:4280 \
   node dist/menulab-web/server/server.mjs                             # http://localhost:4280
   ```

   For UI development use `npm start` instead (dev server on 4280 with the `/api` proxy, no server telemetry).

4. Follow [The walkthrough](#the-walkthrough).

## Mode 2 — everything in containers (`app` profile)

Stop the host API and web first (they use the same ports), then:

```sh
podman compose -f MenuLab/deploy/compose.yaml --profile app up -d --build
podman compose -f MenuLab/deploy/compose.yaml ps        # db-deploy: Exited (0); api, web: Up
```

`db-deploy` publishes the schema with SqlPackage and exits; the API container skips its start-up deploy. Follow
[The walkthrough](#the-walkthrough), then return to the host workflow with
`podman compose -f MenuLab/deploy/compose.yaml --profile app stop api web`.

Changing `compose.yaml` makes `podman compose up` recreate every service, SQL Server included. The data stays in the
`menulab-sqldata` volume.

## The walkthrough

1. **Sign up.** Open <http://localhost:4280/signup>. Keep "I run a single venue" ticked, enter an organization name,
   locale (e.g. `es` / `EUR` / `Europe/Madrid`), your email and a password of 12+ characters. You land in the back
   office with a "verify your email" notice.
2. **Not yet live.** In the back office, open the Location: its guest address (`/v/<slug>`) shows "Not yet available".
3. **Verify the email.** Open Mailpit (<http://localhost:8025>), open "Verify your email to go live", and follow the
   link. The guest address now shows the Location.
4. **Add a table.** On the Location page add table `12`; its QR address is `/v/<slug>/t/12`.
5. **Brand-level lock.** Open the Brand page → "Guest capabilities of this brand". Set "anonymous access" to **Off**
   and tick **Lock**. On the Location's capabilities page the row now reads "Off · Set by Brand … · locked by Brand …",
   and its controls are disabled.
6. **Guest visit.** In a private window open `/v/<slug>/t/12`. The page renders with "Table 12" and asks the guest to
   sign in (only the methods the Location allows are shown; social providers appear only when configured). Create an
   account with email and password: the session continues at table 12, now signed in.
7. **Compare with the specs.** Turn the lock off again; the guest page goes back to allowing anonymous visits. As a
   check of "guests always have a way in", turning off both anonymous access and email sign-in for a Location is refused
   with a message naming it.
8. **Telemetry.** Open the Aspire dashboard (<http://localhost:18890>):
   - *Traces*: the guest page load shows `menulab-browser` (documentLoad) → `menulab-web` (`GET /v/:locationSlug`) →
     `menulab-api` (`GET /api/guest/{slug}/`) → SQL queries, all in one trace.
   - *Metrics*: `menulab-api` → meter `MenuLab` → `menulab.sign_in.attempts` by audience and outcome. Sign in with a
     wrong password a few times to see `failed`, and six times to see `locked_out`.
   - *Structured logs*: "Capability anonymous-access set to Off (locked: True) at Brand …" carries the trace ID (open
     the trace from the log entry) and `menulab.organization.id`. No email address appears anywhere.

## Platform Admin

There is no self-service way to become a Platform Admin. For local testing, grant the role to an existing staff
account directly in the database:

```sql
INSERT INTO [identity].[RoleAssignments] (Id, StaffUserId, Role, ScopeType, ScopeId, OrganizationId, CreatedAt)
SELECT NEWID(), Id, N'PlatformAdmin', N'Platform', NULL, NULL, SYSDATETIMEOFFSET()
FROM [identity].[StaffUsers] WHERE NormalizedEmail = UPPER(N'you@example.test');
```

The back office then shows a "Platform" page to suspend or reinstate Organizations. A suspended Organization's guest
pages show "Unavailable" and its staff cannot sign in.
