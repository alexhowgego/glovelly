## ADDED Requirements

### Requirement: Worker-dependent staging suites open a session explicitly
Staging CI SHALL request a shared window only for suites configured to need scheduled jobs. It SHALL authenticate the request with a staging automation identity distinct from browser fixture users and SHALL use the same expiry and no-extension rules as human testers. A suite SHALL fail setup with an actionable diagnostic if it cannot obtain an active window with enough time for its worker-dependent steps.

#### Scenario: Worker-dependent staging suite starts
- **WHEN** an opted-in staging suite runs
- **THEN** its workflow obtains a window before the worker-dependent steps without requiring a tester to open a modal or operate GCP

#### Scenario: Routine suite starts
- **WHEN** an ordinary suite without worker dependencies or a production smoke suite runs
- **THEN** it does not start a staging worker window
