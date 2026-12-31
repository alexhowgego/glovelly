## MODIFIED Requirements

### Requirement: Administrative permission sets are additive and explicit
The system SHALL define User Administrator, License Administrator, Super Administrator and Staging Tester as code-defined permission sets. User Administrator SHALL grant ManageUsers, License Administrator SHALL grant ManageLicences, Super Administrator SHALL explicitly grant ManageUsers, ManageLicences, ManageSystem, and ManagePermissions, and Staging Tester SHALL grant only StartStagingTestSession. Users SHALL hold zero or more sets and receive the union of their capabilities. New capabilities SHALL NOT automatically be granted by a wildcard. Assignment of Staging Tester SHALL use the existing ManagePermissions assignment and audit path; the capability SHALL only authorise the staging session surface in staging.

#### Scenario: Combined independent sets
- **WHEN** a user holds both User Administrator and License Administrator
- **THEN** the user has ManageUsers and ManageLicences but not ManagePermissions or ManageSystem

#### Scenario: Ordinary user
- **WHEN** an active user has no administrative permission set
- **THEN** the user has no administrative capabilities

#### Scenario: Tester has no unrelated administrative permissions
- **WHEN** an active user holds only Staging Tester
- **THEN** they can access test-session controls in staging but gain no user, licensing, system or permission management authority

#### Scenario: Existing administrator is not automatically elevated
- **WHEN** a user holds an existing administrative set but has not been granted Staging Tester
- **THEN** that set does not grant StartStagingTestSession
