# Spec Delta

## Purpose

Defines the business hierarchy of the platform — Organization, Brand and Location — the settings each Location carries, and how each Organization's data is kept separate from every other Organization's.

## ADDED Requirements

### Requirement: Three-level business hierarchy
The system SHALL model tenants as an Organization (the legal business, and the tenant) that owns one or more Brands, where each Brand owns one or more Locations. Every Brand belongs to exactly one Organization and every Location belongs to exactly one Brand.

#### Scenario: Single restaurant
- **WHEN** an Organization has one Brand with one Location
- **THEN** the system treats it as a complete, valid hierarchy with no further setup required

#### Scenario: Restaurant group with several brands
- **WHEN** an Org Owner creates a second Brand in their Organization and adds Locations to it
- **THEN** both Brands and their Locations appear under the same Organization

#### Scenario: Location cannot change Organization
- **WHEN** a user attempts to move a Location to a Brand of a different Organization
- **THEN** the system rejects the request

### Requirement: Location type
Each Location SHALL have a type from a fixed list (restaurant, bar, café, food truck, kiosk, other) used for display and defaults only.

#### Scenario: Create a bar
- **WHEN** a Location is created with type "bar"
- **THEN** the Location is stored and shown with type "bar"

### Requirement: Location locale settings
Each Location SHALL define a default language, a set of supported languages that includes the default, a currency (ISO 4217 code), a time zone (IANA identifier), and a tax display mode of either tax-inclusive or tax-exclusive. A Location SHALL inherit these values from its Brand's defaults when created.

#### Scenario: Defaults inherited on creation
- **WHEN** a Location is created under a Brand whose defaults are Spanish, EUR, Europe/Madrid, tax-inclusive
- **THEN** the new Location has those same values

#### Scenario: Default language must be supported
- **WHEN** a Location's default language is set to a language not in its supported languages
- **THEN** the system rejects the change with a validation error

#### Scenario: Invalid currency
- **WHEN** a Location's currency is set to a code that is not a valid ISO 4217 code
- **THEN** the system rejects the change with a validation error

### Requirement: Location public identifier
Each Location SHALL have a public, URL-safe identifier (slug) that is unique across the platform and is used in guest-facing addresses.

#### Scenario: Duplicate slug
- **WHEN** a Location is given a slug already used by another Location
- **THEN** the system rejects the change and reports the slug as taken

### Requirement: Location tables
A Location SHALL be able to define zero or more tables, each with a label unique within the Location (for example "12" or "Terrace 3") and its own guest QR address. Tables are optional; a Location without tables uses a single Location-wide QR address.

#### Scenario: Add a table
- **WHEN** a Location Manager adds a table labelled "Terrace 3"
- **THEN** the table gets a QR address that identifies both the Location and that table

#### Scenario: Duplicate table label
- **WHEN** a table is added with a label already used in the same Location
- **THEN** the system rejects it with a validation error

#### Scenario: Location without tables
- **WHEN** a Location has no tables
- **THEN** its Location-wide QR address is the only guest entry point

### Requirement: Tenant data isolation
All data owned by an Organization SHALL be visible and changeable only by users acting within that Organization, except Platform Admins acting through platform administration functions.

#### Scenario: Cross-tenant read blocked
- **WHEN** a staff member of Organization A requests a Brand belonging to Organization B by its identifier
- **THEN** the system responds as if the Brand does not exist

#### Scenario: Cross-tenant write blocked
- **WHEN** a staff member of Organization A attempts to modify a Location of Organization B
- **THEN** the system rejects the request and no data changes

### Requirement: Organization suspension
A Platform Admin SHALL be able to suspend and reinstate an Organization. While suspended, the Organization's staff SHALL NOT be able to sign in to its back office and its Locations SHALL NOT be reachable by guests.

#### Scenario: Suspended organization
- **WHEN** a Platform Admin suspends an Organization
- **THEN** its staff sign-in attempts are refused with a "suspended" message and its guest pages show an "unavailable" message

#### Scenario: Reinstated organization
- **WHEN** a Platform Admin reinstates a suspended Organization
- **THEN** staff sign-in and guest access work again with all data intact

### Requirement: Deactivating brands and locations
An Org Owner or Org Admin SHALL be able to deactivate and reactivate a Brand or Location without deleting its data. A deactivated Location SHALL NOT be reachable by guests; deactivating a Brand SHALL make all its Locations unreachable by guests.

#### Scenario: Deactivate a location
- **WHEN** a Location is deactivated
- **THEN** guests opening its address see an "unavailable" message and staff still see it marked as inactive

#### Scenario: Last active location
- **WHEN** an Org Owner deactivates the only active Location of the Organization
- **THEN** the system allows it and the back office remains accessible
