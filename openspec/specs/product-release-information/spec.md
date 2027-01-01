# Product release information

## Purpose

Show signed-in users which production release is running and give them access to that release's notes.

## Requirements

### Requirement: Running release version
The signed-in footer SHALL display the active release version supplied by the running production deployment. Local, staging, and unversioned deployments SHALL retain their existing build identity without claiming a production release version.

#### Scenario: Inspect a production release
- **WHEN** a signed-in user opens a deployment identified as `v1.0.1`
- **THEN** the footer displays `v1.0.1` even if GitHub lists a newer release.

#### Scenario: Inspect a staging candidate
- **WHEN** a tester opens the same candidate image in staging
- **THEN** the footer continues to show staging build identity.

### Requirement: Notes for the running release
The signed-in footer SHALL offer an accessible **What's new** view for a versioned production deployment. The view SHALL display that version's changelog notes supplied by the deployment without relying on browser access to GitHub. Release notes SHALL require authentication and be rendered safely.

#### Scenario: Read the deployed version's notes
- **WHEN** a signed-in user opens **What's new**
- **THEN** they see the notes for the version shown in the footer, matching that version's GitHub Release notes.

#### Scenario: No release notes are available
- **WHEN** a deployment is unversioned or matching notes are unavailable
- **THEN** the footer remains usable and does not offer unrelated notes.
