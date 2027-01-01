# Deterministic Documentation Captures Specification

## Purpose
Define isolated, repeatable browser captures for public user-guide imagery.

## Requirements

### Requirement: Documentation screenshots are captured from an isolated fixture
The system SHALL provide a staging-only `Glovelly Docs` fixture account separate from the UAT regression account. It SHALL reset the documentation account's owned data before capture, seed a fixed scenario, and authenticate the documentation capture suite only as that predefined account.

#### Scenario: Capture run begins
- **WHEN** the documentation screenshot suite starts against staging
- **THEN** it removes prior documentation-account data, seeds the fixed scenario, and does not alter UAT or non-documentation user data

#### Scenario: Ordinary staging UAT runs
- **WHEN** the general staging UAT suite runs with or without a trait filter
- **THEN** it excludes the documentation capture suite, which runs separately in its dedicated capture job

#### Scenario: Capture run is repeated
- **WHEN** the documentation screenshot suite runs after a prior successful, failed, or cancelled capture
- **THEN** its initial reset produces the same owned fixture state before capture

### Requirement: Documentation fixture cleanup is ownership and storage aware
The documentation fixture reset SHALL remove the documentation account's owned relational data and associated storage-backed attachments, and SHALL reset profile/default state that affects captured UI. The capture suite SHALL attempt final cleanup regardless of capture success.

#### Scenario: Capture run finishes
- **WHEN** a documentation screenshot capture succeeds or fails after seeding data
- **THEN** the suite attempts to restore the documentation account to its known blank state without deleting the account identity or other users' data

### Requirement: Captures are deterministic, real application views
The documentation capture suite SHALL produce named light and actual-dark Glovelly UI PNG candidates from real authenticated application views using a fixed browser version, viewport, locale, timezone, colour scheme, reduced-motion setting, and browser clock. It SHALL set the explicit Glovelly theme preference before the application starts, wait for the captured interface to settle, and avoid external delivery or integration side effects.

#### Scenario: Same fixture is captured twice
- **WHEN** two capture runs use the same deployed application revision, fixed fixture state, and selected Glovelly theme
- **THEN** they produce equivalent named candidates for the selected documented views

#### Scenario: Invoice delivery is documented
- **WHEN** the suite captures the invoice email-review interface
- **THEN** it captures the review state before sending and does not send an email

#### Scenario: A required workspace map is unavailable
- **WHEN** a client or gig workspace capture cannot observe a visible, loaded, stable map
- **THEN** the capture fails without reporting a valid freshness result or approving a missing-map candidate, and provides safe status and request-count diagnostics without provider URLs or credentials

#### Scenario: Captures switch between themes
- **WHEN** the suite finishes light captures and prepares to capture dark workspaces
- **THEN** it remains outside map workspaces long enough for the existing map issuance window to replenish, and fails if map descriptor requests occur during that cooldown

### Requirement: Selected workflow states have paired documentation candidates
The documentation capture suite SHALL capture light and actual-dark candidates for the client workspace, gig workspace, gig expenses and mileage, invoice status, invoice email review, seller profile, and user settings states. Candidate filenames SHALL identify both the workflow state and its light or dark variant so they correspond directly to the reviewed guide assets.

#### Scenario: Capture suite runs against the documentation fixture
- **WHEN** the documentation capture suite authenticates the isolated fixture
- **THEN** it produces one named light candidate and one named actual-dark candidate for each of the seven selected workflow states using only fixture data

#### Scenario: Documentation candidate changes materially
- **WHEN** a paired screenshot candidate is new or its decoded-pixel difference exceeds the documented rasterisation tolerance
- **THEN** the comparison workflow includes its filename, changed-pixel count, and visual diff in the artifact and non-blocking pull-request freshness report

#### Scenario: Documentation candidate differs within tolerance
- **WHEN** a paired screenshot candidate has decoded-pixel differences at or below the documented rasterisation tolerance
- **THEN** the comparison workflow records its changed-pixel count and raw, red-overlay, and magnified-crop diffs in the artifact without requesting pull-request review

#### Scenario: Candidate is re-encoded without pixel changes
- **WHEN** a paired screenshot candidate has different PNG bytes but no decoded-pixel differences from its checked-in asset
- **THEN** the comparison workflow reports it as current and does not request a review or replacement

### Requirement: Live provider imagery and minor colour drift do not trigger stale reports
The comparison SHALL exclude the recorded rectangle of a visible live map image from workspace pixel comparison without modifying the captured candidate. It SHALL record excluded geometry in the review report without provider URLs, compare the surrounding workspace, and apply a documented small per-pixel colour tolerance before its changed-area threshold. Missing map images SHALL not receive a mask. The review guidance SHALL explain that masked content and changes within tolerance still require visual review when relevant.

#### Scenario: Live map tiles change
- **WHEN** a workspace candidate differs from its approved screenshot only inside the recorded map image rectangle
- **THEN** the comparison identifies the excluded rectangle and does not request review solely because the provider imagery changed

#### Scenario: Workspace outside the map changes
- **WHEN** a meaningful change outside the recorded map rectangle exceeds the colour and area tolerances
- **THEN** the comparison requests review and supplies visual differences for the compared region

#### Scenario: The map disappears
- **WHEN** no visible map image is captured
- **THEN** the workspace capture is rejected instead of using a mask to hide the missing map or reporting a completed freshness result

### Requirement: Screenshot drift is reviewable but non-blocking
For same-repository pull requests, the staging CI pipeline SHALL run the documentation capture path after normal staging UAT, compare candidates with the checked-in guide images, upload candidates and comparison output as an artifact, and update one marker-based PR comment with the result and artifact location. Initial screenshot drift SHALL not fail the pipeline, and capture/comment jobs SHALL not receive staging credentials for forked pull requests.

#### Scenario: A documented view changes
- **WHEN** a same-repository pull request changes a captured view relative to its checked-in image
- **THEN** CI reports the affected image in its artifact and PR comment without blocking the pull request

#### Scenario: Forked pull request runs CI
- **WHEN** CI runs for a pull request from a fork
- **THEN** the documentation capture/comment path does not expose staging secrets or write a PR comment

### Requirement: A staging test session does not change documentation captures
Glovelly Docs SHALL lack the Staging Tester permission and SHALL NOT see the Staging tools menu entry or modal. The captured interface SHALL remain equivalent for the same fixture state with a test session active or idle. The existing PR capture workflow SHALL retain its normal screenshot comparison and side-effect constraints without starting a worker session.

#### Scenario: The usual PR documentation capture runs
- **WHEN** the capture suite signs in as Glovelly Docs
- **THEN** the profile menu has no Staging tools entry and the workflow produces and compares its standard light and dark candidates without opening a worker window
