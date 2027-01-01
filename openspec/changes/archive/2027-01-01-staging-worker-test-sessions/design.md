## Context

Staging and production each have three Cloud Scheduler triggers that invoke Cloud Run Jobs directly. Calendar sync and intake recovery run every five minutes; business lifecycle runs every fifteen. Existing wake checks can avoid opening Postgres inside some workers, but Cloud Run has already started billing by that point. The web services can already scale to zero. This change removes idle **job launches** in staging without keeping its main web service warm.

The approved frontend prototype is an uncommitted local modal. It already demonstrates the profile-menu entry, idle and active states, expiry and job cadences. It currently uses `ManageUsers` as a preview gate and browser-local simulated state.

## Goals / Non-Goals

**Goals:** Keep staging idle by default, allow testers and selected CI workflows to open the same bounded worker window, preserve normal asynchronous test journeys during the window, and keep documentation captures independent of the control.

**Non-Goals:** Production schedule tuning, production intake dispatch redesign, a general job administration console, changing worker business logic, or exposing infrastructure details or controls to testers.

## Decisions

### 1. Keep the approved modal and gate it with a dedicated capability

Use the existing permission-set administration and audit flow to add Staging Tester, granting only `StartStagingTestSession`. Resolve effective permission on every request under the existing active-account rules. Show the profile item only when the backend says the feature is available and the user has that capability. Production cannot enable or use the staging surface through a deployment display name, account role or browser flag. Local development can keep a clearly labelled simulation behind an explicit development-only gate.

Keep the current workspace, URL and layout mounted when the modal opens. Read authoritative state on opening and refresh at expiry; show request failures inline and prevent double submission. A failed refresh must not present stale state as current. Use shared frontend session/error handling. Reusing `ManageUsers` would unnecessarily couple testing with user administration; a route or banner would add a new surface outside the approved modal.

### 2. Record one bounded, authoritative window

Provide staging-only read/start operations. The browser start is an authenticated, CSRF-protected mutation with no user-settable duration, environment, job target or overrides. Separately authenticate the CI start operation with an audience-bound Google identity token and an explicit allowlist of the dedicated staging automation principal; do not accept browser cookies, fixture credentials or the existing UAT secret as CI authorisation. Both callers use the same session operation.

Store one private staging state record in Cloud Storage. Use generation preconditions for create and replace, and re-read on conflicts so concurrent requests converge on one window. Use server UTC for `startedAt` and `expiresAt`; an active request returns the existing expiry without renewal. Record the starter identity, actor type and timestamps with the winning write; emit structured start and failure events without credentials. Audit a new window only once logically, with a stable window identifier. Missing state means idle; unreadable or invalid state reports unavailable to the modal and prevents dispatch.

Use a dedicated staging storage boundary so the session writer can manage only the session record and cannot alter job definitions or dispatch records. Postgres would provide transactional updates, but each idle poll could wake the database. Browser state cannot coordinate multiple testers or enforce expiry independently of the browser.

### 3. Check the window before starting any billable job

Use one five-minute Cloud Scheduler trigger with a dedicated identity to invoke a private, request-billed Cloud Run dispatcher with zero minimum instances. Give the dispatcher read access to the session record and separate write access only to its bounded dispatch claims. It has no app database connection or general job management credentials. On each tick, read and validate the active window; select from the three fixed staging job references. Calendar and intake are due on each five-minute slot; business lifecycle is due on the fifteen-minute slots. Use the Scheduler scheduled time for slot identity, server time for expiry, and reject stale ticks or ticks outside the current window. Never backfill missed slots. Recheck expiry immediately before submitting each launch.

Use an atomic conditional claim per job and scheduled slot to avoid duplicate launches from retries or concurrent ticks. If launch acceptance is uncertain after claiming the slot, log it and recover on the next regular slot rather than risk a duplicate; retain claims only long enough to cover the replay window. Keep existing worker wake checks, durable work queues and processor retry rules. A submitted job can finish after expiry.

Grant the dispatcher only the execution permission without overrides on the three named staging job resources. Give the staging web runtime a separate identity for the session write, with no job invocation or Scheduler changes. CI can only request the same bounded window. Direct Scheduler-to-Job calls would bypass the gate, and using the main staging app as the periodic gate would wake its full web stack while idle.

### 4. Coordinate UAT and front-facing documentation

Use an explicit opt-in for staging CI suites with genuine background job dependencies. Open the window immediately before the dependent suite using short-lived credentials from the staging-restricted GitHub workload identity. Report a failed start or insufficient remaining time as a setup failure, rather than extending someone else's window or letting a dependent test time out. Keep existing staging UAT authentication for browser journeys. The existing PR documentation capture signs in as Glovelly Docs, checks that Staging tools is absent, and uses the normal screenshot comparison. It does not start a worker session.

Put the plain-language tester guide at a stable URL linked from the staging preview handoff and from the modal. Explain the affected workflows, shared expiry, cadence and how to start another session after expiry. Update the corresponding Calendar, intake and lifecycle UAT instructions and put IAM, monitoring and rollback in the engineering handbook.

## Risks / Trade-offs

- **Forgotten browser or cancelled CI run** → The server expiry is independent of the browser and workflow, and the dispatcher stops new launches after expiry.
- **Repeated starts by an authorised tester** → Calls cannot renew an active window or increase cadence. Keep grants narrow and auditable; monitor window starts and job costs. Operators can revoke tester access or disable the staging dispatcher if necessary.
- **Retries, storage outages or an ambiguous launch response** → Fail closed on state errors, claim each slot once, emit actionable diagnostics, and let the next valid slot pick up durable work.
- **A capture differs because the worker processed fixture data** → Keep fixture scenarios independent of session state and review the normal light/dark PR screenshot report for unexpected changes. Do not mask the staging control.
- **Savings below forecast** → Compare staging launch counts and dispatcher request/billable time before and after rollout, and reconcile account-level Jobs CPU/memory and secret access after credits. Keep a short rollback path if the dispatcher is unreliable.

## Migration Plan

1. Provision staging storage and IAM before the first deployment. Pause the three legacy staging triggers and let in-flight runs settle. A brief gap in staging background work is acceptable.
2. Deploy the steady state: staging deploys the worker jobs, dispatcher service and one Scheduler trigger; production deploys its worker jobs and three direct triggers. Check idle, active and expired behaviour after a staging deployment, then remove the paused staging triggers.
3. If needed, pause the dispatcher trigger. Staging background work can stay idle until the fix is deployed. To restore direct scheduling, redeploy the previous staging release and resume its direct triggers if paused.
4. Review the first week of staging metrics and the next available cost-table export against the recorded baseline.
