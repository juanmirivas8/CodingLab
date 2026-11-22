# Spec Delta

## Purpose

Defines the fixed set of staff roles, the level of the hierarchy each role is assigned at, and what each role may manage, so that access to back-office functions is predictable and limited to the right Organization, Brand or Location.

## ADDED Requirements

### Requirement: Fixed role catalog
The system SHALL provide exactly these staff roles: Platform Admin (platform scope), Org Owner and Org Admin (Organization scope), Brand Manager (Brand scope), Location Manager and Staff (Location scope). Organizations SHALL NOT be able to define new roles.

#### Scenario: Assigning a role at the wrong level
- **WHEN** someone attempts to assign the Brand Manager role at Location scope
- **THEN** the system rejects the assignment

### Requirement: Role assignments are scoped
A role assignment SHALL link one staff account, one role and one scope (an Organization, Brand or Location matching the role's level). A staff account MAY hold several assignments, including in different Organizations.

#### Scenario: Manager of two locations
- **WHEN** a staff account is Location Manager of Location X and of Location Y
- **THEN** they can manage both and no other Location

#### Scenario: Staff in two organizations
- **WHEN** a staff account holds roles in Organization A and Organization B
- **THEN** the back office lets them choose which Organization to work in, and shows only that Organization's data at a time

### Requirement: Scope inheritance downward
A role assigned at a higher level SHALL apply to everything beneath it: Organization-scope roles cover all its Brands and Locations, and Brand-scope roles cover all that Brand's Locations.

#### Scenario: Brand Manager sees all brand locations
- **WHEN** a Brand Manager of Brand B opens the location list
- **THEN** they see all Locations of Brand B and none of other Brands

### Requirement: Role permissions
Permissions SHALL be: Org Owner — everything in the Organization, including managing Org Owners; Org Admin — everything except managing Org Owners; Brand Manager — edit their Brand, its Locations, tables, guest capabilities and staff at or below Brand scope; Location Manager — edit their Location, its tables, guest capabilities and Staff-role assignments; Staff — read-only access to their Location's back office.

#### Scenario: Org Admin cannot remove an owner
- **WHEN** an Org Admin attempts to remove the Org Owner role from someone
- **THEN** the system refuses

#### Scenario: Location Manager invites staff
- **WHEN** a Location Manager invites someone as Staff of their Location
- **THEN** the invitation is created

#### Scenario: Location Manager cannot grant higher role
- **WHEN** a Location Manager attempts to invite someone as Brand Manager
- **THEN** the system refuses

#### Scenario: Staff is read-only
- **WHEN** a Staff user attempts to change a Location setting
- **THEN** the system refuses

### Requirement: Organization always has an owner
An Organization SHALL always have at least one Org Owner.

#### Scenario: Removing the last owner
- **WHEN** an Org Owner attempts to remove their own Org Owner role while being the only one
- **THEN** the system refuses and asks them to appoint another Org Owner first

### Requirement: Platform Admin limits
A Platform Admin SHALL be able to list Organizations and suspend or reinstate them, and SHALL NOT edit an Organization's Brands, Locations or guest capabilities through the back office unless they also hold a role in that Organization.

#### Scenario: Platform Admin suspends
- **WHEN** a Platform Admin suspends Organization A
- **THEN** the suspension succeeds and is recorded with who did it and when

#### Scenario: Platform Admin edits location
- **WHEN** a Platform Admin without a role in Organization A attempts to edit one of its Locations
- **THEN** the system refuses
