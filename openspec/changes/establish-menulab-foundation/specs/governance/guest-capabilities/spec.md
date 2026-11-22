# Spec Delta

## Purpose

Lets each business decide what guests can or cannot do at its Locations through a catalog of named guest capabilities, set at Organization, Brand or Location level, where a higher level can lock a setting so lower levels cannot override it (menu governance).

## ADDED Requirements

### Requirement: Guest capability catalog
The platform SHALL define a fixed catalog of guest capabilities, each with a key, a description and a platform default (on or off). Businesses SHALL NOT add capabilities. The initial catalog SHALL contain: anonymous access, Google sign-in, Facebook sign-in, Apple sign-in, email and password sign-in, and view menu.

#### Scenario: Catalog listed in back office
- **WHEN** a Location Manager opens the guest capabilities page
- **THEN** every catalog capability is listed with its description and current effective value

#### Scenario: New capability added by a later release
- **WHEN** the platform adds a capability to the catalog
- **THEN** every Location uses its platform default until a level sets it

### Requirement: Settings per level
An Organization, a Brand and a Location SHALL each be able to set any capability to on, off, or inherit (no setting at this level). Only roles that manage that level SHALL change its settings.

#### Scenario: Location turns a capability off
- **WHEN** a Location Manager sets "Facebook sign-in" to off for their Location
- **THEN** that Location's effective value is off and sibling Locations are unaffected

#### Scenario: Return to inherit
- **WHEN** a Location's explicit setting is changed back to inherit
- **THEN** its effective value is again determined by its Brand, Organization or platform default

### Requirement: Locking a setting
An Organization or Brand level SHALL be able to lock a capability it sets, so no level beneath it can override that capability while the lock is in place.

#### Scenario: Organization locks a capability
- **WHEN** an Org Owner sets "anonymous access" to off and locks it
- **THEN** every Brand and Location of the Organization has it off, and attempts to change it below are refused

#### Scenario: Existing lower settings while locked
- **WHEN** a Location had "anonymous access" set to on before the Organization locked it off
- **THEN** the Location's setting is kept but shown as overridden by the Organization lock, and becomes effective again if the lock is removed

#### Scenario: Brand locks within an unlocked organization
- **WHEN** the Organization has not locked "Apple sign-in" and a Brand Manager sets it on and locks it
- **THEN** all Locations of that Brand have it on and cannot change it

### Requirement: Effective value resolution
The effective value of a capability for a Location SHALL be determined in this order: the highest level holding a lock (Organization before Brand); otherwise the nearest explicit setting (Location, then Brand, then Organization); otherwise the platform default.

#### Scenario: Nearest explicit setting wins
- **WHEN** the Organization sets "view menu" on, the Brand sets it off, and the Location inherits, with no locks
- **THEN** the Location's effective value is off

#### Scenario: Lock beats nearer setting
- **WHEN** the Organization locks "Google sign-in" on and the Location had set it off
- **THEN** the Location's effective value is on

#### Scenario: Nothing set
- **WHEN** no level sets "email and password sign-in"
- **THEN** the effective value is the platform default

### Requirement: Explain the effective value
For every capability at a Location, the back office SHALL show the effective value, which level it comes from, and whether it is locked and by which level.

#### Scenario: Show source of value
- **WHEN** a Location Manager views a capability whose value comes from a Brand lock
- **THEN** the page shows the value, "set by Brand <name>", and "locked"

### Requirement: Guests always have a way in
The system SHALL reject any settings change that would leave an active Location with no effective guest entry method (anonymous access or at least one guest sign-in method that is both enabled and configured on the platform).

#### Scenario: Disabling the last entry method
- **WHEN** a Location has only anonymous access effective and a manager tries to turn it off
- **THEN** the change is rejected with a message naming the affected Location

### Requirement: Guest pages honour effective capabilities
Guest-facing behaviour SHALL follow the Location's effective capabilities at the time of each request.

#### Scenario: Capability changes during a visit
- **WHEN** a Location turns off "view menu" while a guest session is open
- **THEN** the guest's next request no longer shows the menu

### Requirement: Settings changes are audited
Every change to a capability setting or lock SHALL be recorded with the level, the capability, the old and new value, who made it and when.

#### Scenario: Audit entry
- **WHEN** a Brand Manager locks "Apple sign-in"
- **THEN** an audit entry records the Brand, capability, previous and new state, the manager and the timestamp
