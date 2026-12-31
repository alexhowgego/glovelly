## ADDED Requirements

### Requirement: A staging test session does not change documentation captures
Glovelly Docs SHALL lack the Staging Tester permission and SHALL NOT see the Staging tools menu entry or modal. The captured interface SHALL remain equivalent for the same fixture state with a test session active or idle. The existing PR capture workflow SHALL retain its normal screenshot comparison and side-effect constraints without starting a worker session.

#### Scenario: The usual PR documentation capture runs
- **WHEN** the capture suite signs in as Glovelly Docs
- **THEN** the profile menu has no Staging tools entry and the workflow produces and compares its standard light and dark candidates without opening a worker window
