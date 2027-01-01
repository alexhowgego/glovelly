# Deployment Pipeline

Glovelly deploys as a single container image to Google Cloud Run. GitHub Actions builds, tests, publishes, and deploys the image.

## Container Build

The root `Dockerfile` uses a multi-stage build:

1. Build the Vite frontend with Node.
2. Restore and publish the ASP.NET Core backend and worker with the .NET SDK.
3. Copy the frontend `dist` output into the backend publish output under `wwwroot`.
4. Build a self-contained Linux EF Core migration bundle from `backend/Glovelly.Migrations` and copy it into the final image as `/app/efbundle`.
5. Run the final image on the ASP.NET Core runtime image.

The final image exposes port `8080` and starts `Glovelly.Api.dll`, respecting Cloud Run's `PORT` environment variable. It also includes `Glovelly.Worker.dll` under `/app/worker` so Cloud Run Jobs can run non-interactive commands from the same image, and `/app/efbundle` so database migrations can run from the same immutable artifact.

### Dependency servicing

Keep `Directory.Packages.props`, the `dotnet-ef` version in `.config/dotnet-tools.json`, and both .NET image tags in `Dockerfile` serviced together. The current .NET 10 baseline is SDK 10.0.404 / runtime 10.0.15. Updating a standalone NuGet dependency does not patch the shared ASP.NET Core runtime; the self-contained migration bundle also needs rebuilding with the serviced SDK. Rebuild and deploy the image through the normal pipeline to apply these changes to services and jobs.

For a compatible dependency-maintenance pass, use `dotnet package list --outdated --highest-minor` and `dotnet package list --vulnerable --include-transitive`, then run `npm outdated` / `npm audit` separately in all three frontend directories. Preserve each frontend's existing major-version (and pre-1.0 minor-version) constraints and commit the matching lockfiles. Run `./verify.sh`, both Astro sites' check/build commands, and UAT Release compilation; browser validation remains in Ubuntu CI.

## Database Migrations

Database migrations run as an explicit Cloud Run Job, not during web application startup. The deployment job uses the same image URI that will be deployed to the Cloud Run service and binds `ConnectionStrings__Glovelly` from Secret Manager. The job runs `/app/efbundle` with the target connection string and fails the deployment if the bundle exits unsuccessfully.

The migration job is one-shot, single-task, non-retrying, and bounded by a task timeout. Re-running the same bundle is safe because EF applies only migrations missing from `__EFMigrationsHistory`.

The initial migration baseline is a special adoption step. `20260717214619_InitialBaseline` creates the full schema for fresh databases, but existing staging and production databases must be registered as already having applied it with the guarded SQL in `docs/engineering/register-initial-baseline.sql`. Do not run the baseline DDL against existing databases. After registration, normal deployments use the migration job and bundle path below.

The release order is:

1. Build and test the application image and migration bundle.
2. Execute pending migrations against staging.
3. Deploy the staging service revision.
4. Run staging UAT.
5. Accept a protected version tag for the exact staging-tested commit.
6. Execute the exact same migration artifact against production.
7. Deploy the production service revision.
8. Run production smoke tests.
9. Publish the matching changelog notes as a GitHub Release.

If migration execution fails, the corresponding service revision is not deployed. The workflow prints recent Cloud Run Job logs to make the failure actionable.

## Worker Commands

Local Calendar sync queue draining can be run with:

```bash
dotnet run --project backend/Glovelly.Worker -- calendar-sync drain
```

Useful options are:

```bash
dotnet run --project backend/Glovelly.Worker -- calendar-sync drain --max-items 100 --max-duration-seconds 55
```

The deployed container can run the same command via the published worker DLL:

```bash
dotnet worker/Glovelly.Worker.dll calendar-sync drain
```

Business lifecycle advancement, including automatic gig completion and invoice overdue transitions, can be run with:

```bash
dotnet run --project backend/Glovelly.Worker -- business-lifecycle advance
```

The deployed container can run the same command via the published worker DLL:

```bash
dotnet worker/Glovelly.Worker.dll business-lifecycle advance
```

The CI deployment creates or updates Cloud Run Jobs for these commands. The production deploy manages three direct Cloud Scheduler triggers; the staging deploy manages the private [staging worker dispatcher](staging-worker-sessions.md) and its single Scheduler trigger. The jobs use the release image and worker runtime settings; the staging dispatcher has a separate identity and no business database or Secret Manager bindings.

The default Calendar sync job name is `<cloud-run-service>-calendar-sync` and can be overridden with `GCP_CALENDAR_SYNC_JOB_NAME`. The production trigger defaults to `<job-name>-schedule` every five minutes, with overrides via `GCP_CALENDAR_SYNC_SCHEDULER_NAME` and `CALENDAR_SYNC_SCHEDULE`. Use `GCP_SCHEDULER_LOCATION` to override the Scheduler region for either environment.

The default Business lifecycle job name is `<cloud-run-service>-business-lifecycle` and can be overridden with `GCP_BUSINESS_LIFECYCLE_JOB_NAME`. The production trigger defaults to `<job-name>-schedule` every fifteen minutes, with overrides via `GCP_BUSINESS_LIFECYCLE_SCHEDULER_NAME` and `BUSINESS_LIFECYCLE_SCHEDULE`. Staging cadences are defined by the dispatcher.

## GitHub Actions

The main workflow is `.github/workflows/main.yml`.

It currently:

1. checks out the repository
2. sets up .NET
3. restores dependencies
4. validates EF migrations against a disposable PostgreSQL database once a baseline snapshot exists
5. runs backend tests with `dotnet test --solution glovelly.sln --no-restore --max-parallel-test-modules 1`
6. authenticates to Google Cloud through Workload Identity Federation
7. sets up Docker Buildx
8. builds and optionally pushes the image
9. pushes images to Artifact Registry
10. runs the database migration job before eligible Cloud Run service deployments
11. deploys eligible builds to Cloud Run
12. deploys the Calendar sync and Business lifecycle Cloud Run Jobs and Scheduler triggers
13. comments a staging preview URL on same-repository pull requests

Workload Identity Federation is preferred because it avoids storing long-lived Google service account JSON keys in GitHub.

### Retain deployed container images

Cloud Run Jobs still need their image in Artifact Registry when they start a new execution. Each environment has two movable keep tags: `deployed-staging` and `deployed-staging-candidate`, or `deployed-production` and `deployed-production-candidate`.

The workflow runs one rollout at a time per environment. It points the candidate tag at the new digest before migrations, then deploys the service and jobs by digest. After those steps succeed, it moves the deployed tag to the candidate digest. Both tags then protect the same image; the old digest becomes eligible for normal cleanup if no other keep tag points to it. The deployment service account uses its existing Artifact Registry Writer access to move tags.

To set up retention on the existing `glovelly` repository (`glovelly-dev`, `europe-west1`):

1. In Google Cloud Console, open **Artifact Registry → Repositories → glovelly → Edit Repository**. Under **Cleanup policies**, choose **Dry run** and add a **Conditional keep** policy named `KeepDeployedImages`. Set **Tag state** to **Tagged** and **Tag prefixes** to `deployed-`. Leave the age fields blank and save without changing the existing policies.
2. Before the first rollout with these tags, set each environment's `deployed-<environment>` tag to the digest used by its service and jobs. If a job uses a tag, resolve it to a digest first. If an environment is already split across releases, finish or roll back that rollout first; protect any still-referenced digest with a temporary `deployed-` tag if needed. If an image is missing, deploy a replacement. To backfill the deployed tag:

   ```bash
   image=europe-west1-docker.pkg.dev/glovelly-dev/glovelly/glovelly
   environment=production # or staging
   digest=sha256:REPLACE_WITH_IMAGE_DIGEST
   gcloud artifacts docker tags add "${image}@${digest}" \
     "${image}:deployed-${environment}"
   ```

3. After the next cleanup evaluation (allow about a day), review the dry-run deletion candidates in Artifact Registry Data Access audit logs and confirm the protected digests are absent. This requires Artifact Registry Data Write logging. Then switch the repository back to **Delete artifacts**.

If rollout fails before promotion, both digests stay protected. Rerun the failed deployment job to retry the same digest. A different digest is blocked while the candidate and deployed tags disagree. If recovering manually, finish deploying the candidate or restore the previous release. Verify the serving revisions and all job definitions reference the recovered digest before reconciling the tags: on completion, move `deployed-<environment>` to the candidate; on rollback, move `deployed-<environment>-candidate` back to the restored digest. Don't move either tag while CI is deploying to that environment. The keep policy does not discover Cloud Run references or guarantee retention of previous releases after promotion.

## Environments

GitHub Environments are used for environment-specific deployment metadata and visibility. Internal pull requests and `main` CI use `staging`; the trusted tag release controller on `main` uses `production`.

Important distinction:

- GitHub environment variables/secrets are for CI/CD deployment-time configuration.
- Repository secret `CI_POSTGRES_PASSWORD` supplies the disposable PostgreSQL service-container password. Migration validation and backend PostgreSQL tests receive the same secret through step-scoped `PGPASSWORD` (Npgsql's password fallback), keeping credentials out of connection strings and command arguments. Do not reuse staging or production credentials. Fork and Dependabot PR runs without access to this secret cannot initialize the authenticated service; no hardcoded password or trust-authentication fallback is provided.
- Google Secret Manager and Cloud Run configuration are the source for runtime secrets and production application configuration where possible.

Avoid duplicating secret ownership unnecessarily. Runtime secrets should generally live with the runtime platform.

## Tagged Production Releases

The annotated `v1.0.0` at `c6ee3c4393edb1472a87945f5601726266c85493` records the adopted production baseline. It has no publication or deployment action. The first prospective release is `v1.0.1`.

### One-time setup

- Configure `RELEASE_OWNER_ID` as the release owner's numeric GitHub account ID. Restrict creation of `v*` tags to the release owner (the sole repository admin), and enforce separate update/deletion rules with no routine bypass. Review creation bypass if repository administration changes.
- Allow only the `main` branch in the `production` environment. The tag push is approval; no environment reviewer is required.
- Set production environment variable `RELEASE_STATE_BUCKET` to the private bucket for `glovelly-production-release.json`. The existing deployer requires object read, create and replace permissions in that bucket. The state is updated with generation preconditions; do not edit or remove it to unblock an ordinary retry. The deployer is still shared across workflows; Google Cloud isolation is tracked in [#316](https://github.com/alexhowgego/glovelly/issues/316).
- Leave repository variable `TAG_RELEASES_ENABLED` unset until rehearsal. The controller will verify the tag and inspect staging evidence without entering the production environment. Confirm the tag-only request, exact source, staging candidate and expected production skip before setting it to `true`. Rerun the verified controller or rerun the original request as the release owner to activate promotion.

### Prepare, promote, and retry

1. Review `Unreleased` in `CHANGELOG.md`, choose the version, move the notes into a dated top version section, and merge. A changelog-only merge also runs staging. For the initial cutover, let any production runs of the old workflow finish before merging.
2. Wait for the `main` workflow for the exact merge commit to succeed. Its immutable candidate artifact identifies the source, serving staging revision, and digest. UAT checks Cloud Run's `K_REVISION` via `/app/metadata` at the configured test URL before and after browser tests. An internal PR or manual staging run is not eligible.
3. Push the annotated matching tag at that tested commit. The controller verifies owner intent and evidence once and hands the verified request to the production job. Production checks that the tag has not moved before recording the accepted release, then deploys the same digest through migrations, the API, jobs, and schedules. It confirms the serving revision around production smoke and publishes the tagged notes. Production sets `App__ReleaseVersion` to the tag and validates it against the notes bundled in the image. Staging leaves the setting empty.
4. If production fails, inspect the failed step and live revision, then retry the same release. Re-run **all jobs** of the release controller to reacquire its production lock and revalidate. The accepted digest is reused, and a deployment already recorded as complete skips migrations and deployment on retry. GitHub publication can be reconciled if it succeeded before the workflow recorded completion.
5. Candidate evidence expires after 14 days. Re-run **all jobs** on the original `main` push before tagging if its evidence expires, and verify the new attempt's UAT and evidence. Do not deploy a freshly rebuilt digest without successful staging UAT. The `deployed-release-candidate-<run>-<attempt>` keep tags retain tested images independently of the moving staging tags. Periodically remove those candidate-specific tags after the evidence expires, keeping any needed by an incomplete rollout; do not remove either environment's deployed or rollout candidate tag.

If production needs immediate recovery, check migration compatibility before restoring a previous digest. Reconcile the service, jobs and keep tags using the retention procedure above. A failed accepted release blocks subsequent releases until it is finished or an operator has reconciled the state; an absent GitHub Release alone does not establish that production was untouched.

## Runtime Configuration

Cloud Run receives non-secret environment variables for values such as deployment name, bucket names, email mode/display names, MCP issuer/resource URLs, client display/scopes, and Vertex AI set-list interpretation/chart-ranking settings.

The app uses SignalR for authenticated workspace invalidation events at `/workspace-events`. Cloud Run supports these WebSocket connections, but deployments should use a timeout long enough for active browser sessions and reconnects. While the default in-memory SignalR hub has no distributed backplane, keep the service on a single instance or treat events as best-effort with the frontend focus/visibility refresh as a fallback.

Secrets are bound from Secret Manager for values such as:

- Google OAuth client ID and client secret
- database connection string
- Resend API key
- email sender addresses
- MCP OAuth client ID and client secret
- MCP OAuth redirect URI values

Set list chart matching defaults to deterministic ranking. To enable Gemini-backed ranking in a GitHub Environment, set `SET_LIST_CHART_RANKING_PROVIDER` to `VertexAi`. Optional override variables are `SET_LIST_CHART_RANKING_VERTEX_AI_PROJECT_ID`, `SET_LIST_CHART_RANKING_VERTEX_AI_LOCATION`, and `SET_LIST_CHART_RANKING_VERTEX_AI_MODEL`; the workflow otherwise uses the deployment project, deployment region, and `gemini-3.1-flash-lite`. The Cloud Run runtime service account must have permission to call Vertex AI, for example `roles/aiplatform.user`.

Set-list interpretation is AI-only. The workflow always supplies `SetListInterpretation__VertexAiProjectId`, `SetListInterpretation__VertexAiLocation`, and `SetListInterpretation__VertexAiModel`, using `GCP_PROJECT_ID`, `eu`, and `gemini-3.1-flash-lite` unless the GitHub Environment overrides them with `SET_LIST_INTERPRETATION_VERTEX_AI_PROJECT_ID`, `SET_LIST_INTERPRETATION_VERTEX_AI_LOCATION`, or `SET_LIST_INTERPRETATION_VERTEX_AI_MODEL`. The runtime service account must have `roles/aiplatform.user`, and the Vertex AI API must be enabled before deploying this feature. These are non-secret variables; do not put service-account credentials in GitHub secrets.

Do not commit secret values, OAuth client secrets, Resend API keys, database connection strings, or user-specific credential material.

## GCP Resources

The deployment depends on:

- Cloud Run service hosting the app
- Cloud Run Job that executes the EF migration bundle before service deployment
- Cloud Run Job that drains the Calendar sync queue
- Cloud Scheduler trigger that invokes the Calendar sync job
- Artifact Registry repository for the container image
- Workload Identity Federation pool/provider for GitHub Actions
- Google service accounts for deployment and runtime
- Google Secret Manager secrets for production runtime values
- Google Cloud Storage bucket for blob-backed features where configured
- Vertex AI API and runtime service account permissions when set-list interpretation or Gemini-backed chart ranking is enabled
- Firebase Hosting custom domain mapping for `glovelly.net`
- custom domain mapping for `menu.glovelly.net`
- custom domain mapping for `staging.glovelly.net`
- GitHub Pages custom domain mapping for `handbook.glovelly.net`

## Pull Requests

Pull requests from the same repository can build, push, deploy to the staging service, and receive a staging preview comment. External fork pull requests do not receive the same privileged GCP authentication path.

## Handbook Publishing

The Glovelly Handbook is built with DocFX from the Markdown files under `docs/`.

- `.github/workflows/docs-pr.yml` validates the handbook build on pull requests that touch documentation.
- `.github/workflows/docs.yml` builds the handbook from `main` and publishes `docs/_site` to GitHub Pages.

The public handbook URL is `https://handbook.glovelly.net`.
