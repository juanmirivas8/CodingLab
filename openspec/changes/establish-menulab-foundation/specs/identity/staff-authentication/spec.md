# Spec Delta

## Purpose

Defines how restaurant staff and platform administrators get accounts and sign in to the back office, keeping staff identities separate from guest identities.

## ADDED Requirements

### Requirement: Staff and guest audiences are separate
The system SHALL keep staff accounts and guest accounts as separate audiences. A guest session or guest account SHALL NOT grant access to any back-office function, even if it uses the same email address as a staff account.

#### Scenario: Same email used by a guest
- **WHEN** a person with a guest account signs in on the guest side using an email that also belongs to a staff account
- **THEN** they receive only guest access and no back-office access

### Requirement: Email and password sign-in for staff
Staff SHALL be able to sign in with an email address and password. Passwords SHALL meet a minimum length of 12 characters. Repeated failed attempts SHALL temporarily lock the account.

#### Scenario: Valid credentials
- **WHEN** a staff member enters a correct email and password for an active account in an active Organization
- **THEN** they are signed in to the back office

#### Scenario: Lockout after repeated failures
- **WHEN** a staff account has 5 consecutive failed password attempts
- **THEN** further attempts are refused for 15 minutes and the response does not reveal whether the email exists

#### Scenario: Password reset
- **WHEN** a staff member requests a password reset
- **THEN** a single-use, time-limited reset link is emailed and the response is the same whether or not the email exists

### Requirement: Optional two-factor authentication for staff
Staff using email and password SHALL be able to enable two-factor authentication with an authenticator app (time-based one-time codes), and SHALL receive recovery codes when enabling it.

#### Scenario: Sign-in with 2FA enabled
- **WHEN** a staff member with 2FA enabled enters a correct password
- **THEN** they must enter a valid authenticator code or a recovery code before being signed in

### Requirement: Google and Microsoft sign-in for staff
Staff SHALL be able to sign in with a Google or Microsoft account linked to their staff account. A provider SHALL only be offered when it is configured on the platform.

#### Scenario: Linked external account
- **WHEN** a staff member signs in with a Google account linked to their staff account
- **THEN** they are signed in to the back office

#### Scenario: Unlinked external account
- **WHEN** someone signs in with a Microsoft account not linked to any staff account and not part of an organization sign-up or invitation
- **THEN** no staff access is granted and they are told no staff account exists for that login

#### Scenario: Provider not configured
- **WHEN** the platform has no Google credentials configured
- **THEN** the "Sign in with Google" option is not shown

### Requirement: Passkey sign-in for staff
Staff SHALL be able to register one or more passkeys on their account and sign in with a passkey instead of a password.

#### Scenario: Passkey sign-in
- **WHEN** a staff member with a registered passkey chooses passkey sign-in and completes the device check
- **THEN** they are signed in to the back office

#### Scenario: Remove a passkey
- **WHEN** a staff member removes a registered passkey
- **THEN** that passkey can no longer be used to sign in

### Requirement: Staff invitations
Users with permission to manage staff SHALL be able to invite a person by email to a specific role and scope. The invitation SHALL expire after 7 days and SHALL be usable once.

#### Scenario: Accept invitation as new user
- **WHEN** an invited person opens a valid invitation link and creates a password, passkey or links a Google/Microsoft account
- **THEN** their staff account is created with the invited role and scope

#### Scenario: Accept invitation as existing staff
- **WHEN** an invited email already has a staff account
- **THEN** accepting the invitation adds the new role assignment to the existing account

#### Scenario: Expired invitation
- **WHEN** someone opens an invitation older than 7 days
- **THEN** it is refused and the inviter can send a new one

### Requirement: Suspended organization blocks staff sign-in
Staff sign-in SHALL be refused for staff whose only role assignments belong to a suspended Organization.

#### Scenario: Staff of suspended organization
- **WHEN** a staff member whose roles all belong to a suspended Organization signs in with valid credentials
- **THEN** sign-in is refused with a message that the organization is suspended
