# Spec Delta

## Purpose

Lets a food-service business join the platform on its own: one sign-up creates a ready-to-use Organization with a default Brand and Location, owned by the person who signed up.

## ADDED Requirements

### Requirement: Self-service organization sign-up
The system SHALL let an unauthenticated visitor sign up an Organization by providing the organization name, the first Brand name, the first Location name and type, the Location's country/locale settings, and the owner's staff account details.

#### Scenario: Successful sign-up
- **WHEN** a visitor completes the sign-up form with valid data
- **THEN** the system creates one Organization, one Brand, one Location and one staff account, and assigns that account the Org Owner role on the Organization

#### Scenario: Single-restaurant shortcut
- **WHEN** the visitor indicates they run a single venue
- **THEN** the Brand name defaults to the Organization name and the Location name defaults to the Brand name, without asking for them separately

#### Scenario: Invalid data
- **WHEN** the sign-up form is submitted with a missing organization name or invalid locale settings
- **THEN** no records are created and the visitor sees which fields need correcting

### Requirement: Sign-up is atomic
Organization sign-up SHALL either create every record it needs or none of them.

#### Scenario: Failure partway through
- **WHEN** creating the owner account fails after the Organization data was validated
- **THEN** no Organization, Brand or Location remains stored

### Requirement: Owner email verification before go-live
The system SHALL require the Org Owner to verify their email address before any Location of the new Organization becomes reachable by guests. The owner MAY use the back office before verifying.

#### Scenario: Unverified owner
- **WHEN** the owner has not yet verified their email
- **THEN** the back office shows a "verify your email" notice and the Location's guest address shows "not yet available"

#### Scenario: Verified owner
- **WHEN** the owner follows the verification link
- **THEN** the Organization's active Locations become reachable by guests

#### Scenario: Sign-up through Google or Microsoft
- **WHEN** the owner signs up using a Google or Microsoft account whose email the provider reports as verified
- **THEN** the email is treated as verified without a separate verification email

### Requirement: Default guest capability settings on sign-up
A newly created Organization SHALL start with the platform's default guest capability settings, with nothing locked.

#### Scenario: Fresh organization defaults
- **WHEN** an Organization is created through sign-up
- **THEN** its effective guest capabilities equal the platform defaults and every setting is editable at Brand and Location level
