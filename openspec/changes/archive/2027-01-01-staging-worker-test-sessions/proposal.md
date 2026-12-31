## Why

Staging launches Calendar sync, intake recovery and business lifecycle jobs around the clock, even when nobody is testing. Cloud Run charges a minimum per launch even when a worker immediately exits, and November billing showed Cloud Run Jobs accounted for £27.67 of the £33.17 pre-VAT account total.

## What Changes

- Keep scheduled staging jobs idle by default. Let authorised testers open a shared, self-expiring two-hour window from the approved **Profile → Staging tools** modal without leaving their current workspace.
- Give testers one explicit staging capability, and separate session requests from infrastructure execution. During an active window, run the same three staging jobs on their existing cadences.
- Let selected staging CI workflows open a window using their own identity. Keep the documentation fixture unprivileged and the captured workspace UI independent of session state.
- **BREAKING (staging operations only):** Scheduled Calendar propagation, intake recovery and lifecycle advancement require a test session. Explain when to start one in the modal and in tester-facing documentation. Leave production schedules and behaviour unchanged.
- Verify the replacement before retiring the three direct staging triggers and measure the resulting spend.

## Capabilities

### New Capabilities

- `staging-worker-test-sessions`: Tester-facing session controls, bounded shared state, gated dispatch and tester documentation.

### Modified Capabilities

- `capability-based-administration`: Define and enforce an independently assignable Staging Tester permission set.
- `uat-browser-automation`: Allow worker-dependent staging suites to open a window with a separate automation identity.
- `deterministic-documentation-captures`: Keep captures and fixture privileges independent of worker-window status.

## Impact

- Glovelly API authorisation and session endpoints, the local frontend preview and profile modal, and the existing worker deployment scripts.
- Staging-only Cloud Scheduler, private Cloud Run dispatcher, shared session state, and narrowly scoped service identities.
- GitHub staging UAT and capture workflows, tester-facing guides and the engineering deployment runbook.
