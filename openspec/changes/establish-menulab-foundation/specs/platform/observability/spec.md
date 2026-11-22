# Spec Delta

## Purpose

Gives developers visibility, from day one, into what the platform is doing across the guest's browser, the web server and the API: correlated traces, structured logs and business-relevant metrics, without exposing personal data and without telemetry ever affecting the service.

## ADDED Requirements

### Requirement: End-to-end request tracing
Every request that crosses components SHALL be recorded as a single distributed trace covering each component it passes through: the browser, the web server (including server-side rendering), the API and database calls.

#### Scenario: Guest page load from a QR code
- **WHEN** a guest opens a Location's table address and the page is rendered on the server, which calls the API, which queries the database
- **THEN** one trace shows the server render, the API request and the database calls as linked spans, and the browser's page load and later API calls appear in the same trace or are linked to it

#### Scenario: Back-office API call
- **WHEN** a signed-in staff member saves a guest capability setting from the back office
- **THEN** a trace shows the browser request, the API request and the database writes as linked spans

### Requirement: Tenant and audience context on telemetry
Traces, logs and metrics produced while serving a request SHALL carry the identifiers of the Organization and, when known, the Brand and Location involved, plus the audience (staff, guest, or anonymous), so telemetry can be filtered per tenant.

#### Scenario: Filter by organization
- **WHEN** a developer filters telemetry by an Organization identifier
- **THEN** only telemetry from requests served for that Organization is shown

#### Scenario: Requests without tenant context
- **WHEN** a request has no tenant context (for example the health check or platform sign-up)
- **THEN** its telemetry is recorded without tenant identifiers rather than with wrong ones

### Requirement: No personal data in telemetry
Telemetry SHALL NOT contain personal data or secrets: no email addresses, names, phone numbers, IP addresses, passwords, cookies, tokens, authorization headers or query-string credentials. People SHALL be referenced only by internal identifiers.

#### Scenario: Failed staff sign-in
- **WHEN** a staff sign-in fails for an email address
- **THEN** the recorded log and metric show the failure and its reason category, but not the email address

#### Scenario: Request headers
- **WHEN** a request carrying session cookies and an antiforgery header is traced
- **THEN** no cookie or token value appears in any span, log or metric

### Requirement: Structured, correlated logs
Logs SHALL be structured (named fields rather than only free text) and SHALL carry the identifiers of the trace and span they were written in.

#### Scenario: Jump from log to trace
- **WHEN** an error log is written while handling a request
- **THEN** the developer can open the trace of that request from the log entry

### Requirement: Domain metrics
The platform SHALL publish metrics for: staff and guest sign-in attempts by outcome (succeeded, failed, locked out, refused for suspended organization), anonymous guest sessions created, guest capability setting changes, and changes rejected by the "guests always have a way in" rule.

#### Scenario: Lockout counted
- **WHEN** a staff account is locked out after repeated failed sign-ins
- **THEN** the sign-in metric records a "locked out" outcome for the staff audience

#### Scenario: Rejected capability change counted
- **WHEN** a capability change is rejected because it would leave a Location without a guest entry method
- **THEN** the rejection metric increases, tagged with the Organization

### Requirement: Browser errors and page loads reported
The web application SHALL report page loads, client-side navigation timing, and unhandled errors from the browser for both the guest pages and the back office, linked to the trace of the request that served the page.

#### Scenario: Unhandled browser error
- **WHEN** an unhandled error occurs in a guest's browser
- **THEN** the error and the page it happened on are recorded with the guest's audience and Location, and without personal data

### Requirement: Telemetry never affects service
Failure, slowness or absence of the telemetry backend SHALL NOT cause requests to fail or noticeably slow down, and browser telemetry SHALL be accepted only from the platform's own pages and within a size limit.

#### Scenario: Telemetry backend down
- **WHEN** the telemetry backend is unreachable
- **THEN** guest pages, the back office and the API keep working, and telemetry is dropped

#### Scenario: Oversized browser telemetry
- **WHEN** a client sends a browser telemetry payload above the size limit
- **THEN** the payload is rejected without being forwarded
