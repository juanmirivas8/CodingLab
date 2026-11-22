# Spec Delta

## Purpose

Defines how guests are identified when they use a Location's guest pages: anonymously through a QR session, or with a guest account via social login or email and password, subject to the login methods each Location allows.

## ADDED Requirements

### Requirement: Anonymous guest session from a QR code
Opening a Location's guest address (or a table's QR address) SHALL start an anonymous guest session bound to that Location (and table, when present), without asking for any personal data, provided the Location allows anonymous access.

#### Scenario: Scan a table QR code
- **WHEN** a guest opens the QR address of table 12 at an active Location that allows anonymous access
- **THEN** an anonymous guest session is created bound to that Location and table 12

#### Scenario: Location requires an account
- **WHEN** a guest opens a Location whose anonymous access capability is disabled
- **THEN** the guest is asked to sign in with one of the Location's allowed guest login methods before continuing

#### Scenario: Unavailable location
- **WHEN** a guest opens the address of a deactivated Location or one of a suspended Organization
- **THEN** no session is created and an "unavailable" message is shown

### Requirement: Anonymous session lifetime
An anonymous guest session SHALL expire after 4 hours without activity and SHALL be usable only at the Location it was created for.

#### Scenario: Idle session
- **WHEN** an anonymous session has had no activity for more than 4 hours
- **THEN** the next request starts a new anonymous session

#### Scenario: Different location
- **WHEN** a guest with an anonymous session for Location A opens Location B
- **THEN** a separate session for Location B is used

### Requirement: Platform-wide guest accounts
A guest account SHALL belong to the platform, not to an Organization, so one account can be used at any Location that allows account sign-in.

#### Scenario: Same account at two organizations
- **WHEN** a guest signs in at a Location of Organization A and later at a Location of Organization B
- **THEN** the same guest account is used at both

### Requirement: Guest social sign-in
Guests SHALL be able to sign in or create an account with Google, Facebook or Apple, when the provider is configured on the platform and allowed at the current Location.

#### Scenario: First social sign-in
- **WHEN** a guest signs in with a Google account not yet known to the platform at a Location allowing Google sign-in
- **THEN** a guest account is created and linked to that Google account

#### Scenario: Provider not allowed at location
- **WHEN** a Location disallows Facebook sign-in
- **THEN** the Facebook option is not shown on that Location's guest pages

### Requirement: Guest email and password sign-in
Guests SHALL be able to register and sign in with an email and password, when allowed at the current Location. New registrations SHALL require email verification before the account is considered verified.

#### Scenario: Register with email
- **WHEN** a guest registers with an email and a valid password
- **THEN** a guest account is created, a verification email is sent, and the guest is signed in as unverified

#### Scenario: Forgotten password
- **WHEN** a guest requests a password reset
- **THEN** a single-use, time-limited reset link is emailed and the response is the same whether or not the email exists

### Requirement: Upgrade anonymous session to an account
A guest in an anonymous session SHALL be able to sign in or register without losing the session's current Location and table context.

#### Scenario: Upgrade mid-visit
- **WHEN** a guest in an anonymous session at table 12 signs in with Apple
- **THEN** they remain at the same Location and table 12, now identified by their guest account

### Requirement: Guest sign-out and account deletion
Signed-in guests SHALL be able to sign out, and SHALL be able to delete their guest account, which removes their personal data and unlinks all external logins.

#### Scenario: Delete account
- **WHEN** a guest confirms deletion of their account
- **THEN** the account and its personal data are removed and later sign-ins with the same social login create a new account
