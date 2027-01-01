## 1. Approved frontend preview

- [x] 1.1 Prototype and review **Profile → Staging tools** as a modal in the normal signed-in local app, with simulated idle/active state, two-hour expiry and job cadences. Keep the approved prototype in place as the basis for integration.

## 2. Staging permissions and session state

- [x] 2.1 Add Staging Tester and `StartStagingTestSession` to the existing permission resolution, assignment/audit UI and persistence. Verify explicit grant/revocation, no automatic grant to existing roles, and no privilege leakage into user, licence or system administration.
- [x] 2.2 Implement the staging-only session store and fixed server-clock expiry with conditional writes, authoritative readback and auditable attribution. Test missing/unavailable state, concurrent starts, repeated starts and expiry using a controlled clock.
- [x] 2.3 Implement authenticated browser status/start operations and a separate CI-authenticated start operation using the same session service. Verify CSRF protection, capability revocation, principal/audience enforcement, production exclusion and safe responses. Update frontend API types, Vite proxy and service-worker API bypass for any new prefix.

## 3. Dispatch and deployment

- [x] 3.1 Build the private dispatcher with fixed job targets, cadence, slot validation and atomic dispatch claims. Test idle/active/expired/unreadable state, replay, ambiguous launch results and that idle checks never open Postgres.
- [x] 3.2 Provision and verify staging-only storage and IAM boundaries, a request-billed dispatcher with zero minimum instances, and an authenticated five-minute Scheduler tick. Verify the web runtime and CI cannot invoke jobs and the dispatcher cannot run production jobs, use overrides or change schedules.
- [x] 3.3 Define staging deployment as the three jobs plus dispatcher and its trigger, and production deployment as the three jobs plus direct triggers. Keep one-time cutover and rollback in the runbook.

## 4. Tester experience and automation

- [x] 4.1 Wire the approved modal to the authoritative staging API and dedicated capability. Preserve the workspace and URL, show expiry and failures inline, refresh safely, and keep any simulation explicitly development-only and isolated. Test that ordinary users, production users and Glovelly Docs do not see the control.
- [x] 4.2 Add an opt-in session setup step for worker-dependent staging UAT using the dedicated CI identity and an explicit remaining-time check. Keep ordinary smoke runs idle and preserve the documentation fixture's identity and permissions.
- [x] 4.3 Publish tester-facing instructions and link them from the modal and staging preview handoff. Update affected Calendar, intake recovery and lifecycle UAT journeys and document monitoring and operator recovery separately.
- [x] 4.4 In staging, exercise the tester journey and selected Ubuntu worker-dependent suites. Review the normal PR light and dark documentation screenshot report and verify the Glovelly Docs fixture has no Staging tools entry.

## 5. Staging cutover and cost verification

- [x] 5.1 Record baseline staging job launches and account-level cost, then pause the three legacy staging triggers before deploying the dispatcher.
- [x] 5.2 Verify idle/active/expired behaviour after staging deploy, confirm production schedules are intact, and retire the three paused legacy staging triggers after the replacement is accepted.
  - On 31 December 2026, the dispatcher submitted all three staging jobs at 18:30 UTC. After the session expired at 18:33 UTC, the 18:35, 18:40, and 18:45 ticks returned `204` with no worker submissions. End-to-end Calendar propagation was verified during the active session. The three legacy staging triggers were deleted; the dispatcher trigger and all three production triggers remained enabled.
- [ ] 5.3 Compare the first week of job counts and dispatcher billable time with the baseline, then reconcile Cloud Run Jobs and Secret Manager charges net of credits when billing data is available.
