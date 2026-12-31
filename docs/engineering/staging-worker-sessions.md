# Staging worker sessions

[Testing on staging](../uat/staging-worker-sessions.md) is the tester guide. The three jobs remain deployed; only automated scheduling changes. The staging web app records a shared two-hour window. The private dispatcher reads it before launching jobs. Production keeps its direct triggers.

## Provisioning

Keep the following identities in the staging project boundary, even when staging and production share a project:

| Service account ID | Runtime access |
| --- | --- |
| `glovelly-staging-web` | Existing web app staging resources: staging blob bucket, required secret bindings, staging SignalR/auth and enabled provider integrations. Also object read/write on the dedicated session bucket. No dispatcher invocation, jobs execution, or Scheduler administration. |
| `glovelly-staging-dispatcher` | Object viewer on the session bucket, object creator on the claims bucket, and `roles/run.invoker` on each of the three named staging jobs. No roles on the staging web service, production jobs, secrets, or the database. |
| `glovelly-staging-scheduler` | `roles/run.invoker` on the private dispatcher **service** only. Cloud Scheduler's service agent must retain its standard permission to mint the OIDC token. |
| `glovelly-staging-test-ci` | No resource roles. Allow the staging GitHub workload identity to mint its OIDC token through a `roles/iam.workloadIdentityUser` binding on this account restricted to the trusted staging repository/workflow context. Don't grant impersonation to general PR jobs or fixture users. |

Create two private Cloud Storage buckets in the dispatcher region with uniform bucket-level access and public access prevention. Use bucket-scoped `roles/storage.objectUser` for the web session writer, `roles/storage.objectViewer` for the dispatcher on the session bucket, and `roles/storage.objectCreator` for the dispatcher on the claims bucket. Enable object versioning on the session bucket and expire noncurrent versions after 30 days for audit. Expire claims after one day, beyond the replay window; a claim bucket doesn't need version history or soft delete. The staging deployer needs `actAs` on the staging web and dispatcher runtimes and the staging Scheduler identity. It also needs permission to set the dispatcher service's IAM policy so it can bind the Scheduler identity as its invoker.

Read the CI subject with `gcloud iam service-accounts describe "glovelly-staging-test-ci@$GCP_PROJECT_ID.iam.gserviceaccount.com" --format='value(uniqueId)'`. It is the account's immutable numeric Google token subject. The audience is the exact staging origin followed by `/app/staging-test-session/ci`. Configure `DEPLOYMENT_URL` as an origin without a trailing slash so the workflow audience matches the API. A browser fixture password, UAT secret, or staging cookie cannot authenticate that endpoint.

## Configuration

Set these GitHub **staging** environment variables; leave them out of production:

| Variable | Purpose |
| --- | --- |
| `STAGING_SESSION_BUCKET` | Dedicated window storage bucket. |
| `STAGING_DISPATCH_CLAIMS_BUCKET` | Dedicated claim bucket. |
| `STAGING_TEST_CI_SUBJECT` | Numeric subject of `glovelly-staging-test-ci`. |

The staging workflow enables `StagingTestSessions`, sets `ASPNETCORE_ENVIRONMENT=Staging`, and deploys the dispatcher and its five-minute Scheduler trigger. `StagingDispatch__*` settings are set only on the private dispatcher by `.github/scripts/deploy-staging-worker-dispatcher.sh`. Its job names must be distinct `glovelly-staging-*` resources. Grant Staging Tester using the existing permission assignment surface. Do not grant it to Glovelly Docs.

## Verify and cut over

1. Record a baseline: staging job executions grouped by job name, account Jobs CPU/memory and Secret Manager reads net of credits. The 24–30 December 2026 UTC baseline was 2,016 Calendar, 2,017 intake and 671 lifecycle completions in staging (4,704 total). November 2026 recorded £27.67 account-wide in Jobs CPU/memory and £1.74 in secret access, before VAT.
2. Provision the staging buckets, accounts, IAM and GitHub variables before releasing the change. Pause the three old staging triggers (names below are defaults; use the actual names if overridden) and let in-flight executions settle. Staging background processing can be idle until the deploy finishes.

   ```bash
   gcloud scheduler jobs pause glovelly-staging-calendar-sync-schedule --project "$GCP_PROJECT_ID" --location "${GCP_SCHEDULER_LOCATION:-$GCP_REGION}"
   gcloud scheduler jobs pause glovelly-staging-intake-preparation-schedule --project "$GCP_PROJECT_ID" --location "${GCP_SCHEDULER_LOCATION:-$GCP_REGION}"
   gcloud scheduler jobs pause glovelly-staging-business-lifecycle-schedule --project "$GCP_PROJECT_ID" --location "${GCP_SCHEDULER_LOCATION:-$GCP_REGION}"
   ```

3. Deploy staging through CI. Confirm the new trigger invokes the private, request-billed dispatcher with zero minimum instances and no database or secret bindings. Verify unauthenticated and unrelated callers are denied, and the runtime identities cannot invoke out-of-scope jobs or use overrides.
4. Check that idle ticks launch nothing, an active test session launches only the expected jobs, and expiry stops new launches. Run the affected Ubuntu UAT and review the normal PR documentation screenshot report for unexpected changes. Once verified, delete the three paused staging triggers. The production triggers need no changes.

For a staging UAT workflow that needs workers, opt in with `require_worker_session: true`. The workflow asks for at least 30 minutes remaining immediately before Playwright starts; a shorter live session is not renewed. The normal PR documentation capture signs in as Glovelly Docs, checks that Staging tools is absent, and compares its candidates with the approved screenshots. It does not request a worker session.

For the hosted worker-session rehearsal, use **Actions → Glovelly UAT → Run workflow**. This manual entry point always targets staging and requests a worker session. Use the optional trait filter if you only need to run a selected suite.

## Rollback and monitoring

If the dispatcher misbehaves, pause `glovelly-staging-worker-dispatcher` in Cloud Scheduler and let submitted jobs finish. It's fine to leave staging jobs idle while fixing the issue. If direct scheduling must be restored, redeploy the last staging release before this change and resume its direct triggers if still paused. Pause the direct triggers again before retrying the cutover, and resume the dispatcher trigger if it was paused during rollback.

Use structured staging session start logs, private dispatcher job/slot logs and Cloud Run Jobs execution counts to verify expected behaviour. Investigate storage failures, ambiguous launches and scheduler authentication errors. A claimed slot is not retried when launch acceptance is unknown; the next regular slot can pick up remaining durable work. Check the first week of dispatcher request and billable time versus staging jobs avoided. Reconcile net Jobs CPU/memory and Secret Manager costs once the corresponding billing export is available.
