# Glovelly

[![Glovelly CI/CD](https://github.com/alexhowgego/glovelly/actions/workflows/main.yml/badge.svg)](https://github.com/alexhowgego/glovelly/actions/workflows/main.yml)
[![Glovelly UAT](https://github.com/alexhowgego/glovelly/actions/workflows/uat.yml/badge.svg)](https://github.com/alexhowgego/glovelly/actions/workflows/uat.yml)

Glovelly is a personal business platform for managing my self-employed music work.

## Public URLs

- Public site: [https://glovelly.net](https://glovelly.net)
- Production application: [https://menu.glovelly.net](https://menu.glovelly.net)
- Staging site: [https://staging.glovelly.net](https://staging.glovelly.net)
- User guide: [https://docs.glovelly.net](https://docs.glovelly.net)
- Technical handbook: [https://handbook.glovelly.net](https://handbook.glovelly.net)

## Handbook

The repo-owned Glovelly Handbook starts at [docs/index.md](docs/index.md). Use the [UAT and regression section](docs/uat/index.md) for manual pre-merge testing journeys.

The handbook can also be built as a local DocFX site:

```bash
dotnet tool restore
dotnet tool run docfx docs/docfx.json --serve
```

Changes pushed to `main` are published to GitHub Pages at `https://handbook.glovelly.net`.

### MCP contract snapshots and generated docs

The MCP tool catalog is treated as a public integration contract. Intentional tool contract changes should update both the test snapshot and generated public docs in the same pull request.

When you intentionally change MCP tool names, descriptions, safety metadata, input schemas, or output schemas, run:

```bash
UPDATE_MCP_SNAPSHOT=1 UPDATE_MCP_DOCS=1 dotnet test --project backend/Glovelly.Api.Tests/Glovelly.Api.Tests.csproj -- --filter-class '*McpToolCatalog*'
```

This refreshes:

- `backend/Glovelly.Api.Tests/Contracts/mcp-tools.snapshot.json`: the checked-in test contract snapshot.
- `docs/mcp-tools.md`: human-readable MCP tool documentation.
- `docs/mcp-tools.json`: machine-readable MCP capability manifest.

After regenerating, review the diff carefully. These files should only change when the MCP public contract has intentionally changed. Then run the MCP-focused tests:

```bash
dotnet test --project backend/Glovelly.Api.Tests/Glovelly.Api.Tests.csproj -- --filter-class '*Mcp*'
```

## Current Scope (v1)
- Client and gig tracking
- Gig expenses and receipt attachments
- Invoice generation, issue, reissue, PDF download, email delivery, and Google Drive publishing
- Seller profile, personal invoice/default settings, and connected-service management
- Local Free/Solo/Pro plans, audited manual licensing, UK-calendar-month first-issue allowances, and plan-aware income reporting (no payment-provider integration). See [plans and entitlements](docs/engineering/plan-entitlements.md).
- Google Sheets set list import from linked gig attachments, with review, audit, and re-import history
- Google Calendar sync for confirmed and completed gigs
- Admin access management and access request workflow
- MCP read-only business tools and staged imported-gig review

## Tech Stack
- Frontend: React + Vite
- Backend: ASP.NET Core Web API
- Database: PostgreSQL in deployed environments; EF in-memory fallback for local development/tests when no connection string is configured
- Background work: `Glovelly.Worker` run via Cloud Run Jobs and Cloud Scheduler

## Local Development

Use Node.js 24 and a serviced .NET 10 SDK (10.0.404 or newer, including ASP.NET Core runtime 10.0.15 or newer). Check `dotnet --list-runtimes` as well as package versions: restoring NuGet packages does not patch the locally installed shared runtime.

Run both the frontend and backend together from the repo root:

```bash
./run-dev.sh
```

This starts:
- Frontend: `http://localhost:5173`
- Backend API: `http://localhost:5153`
- Swagger UI: `http://localhost:5153/swagger`

If you want the in-memory local development database to auto-seed your own Glovelly admin user, create a git-ignored local config file from the example:

```bash
cp .glovelly.dev.local.example .glovelly.dev.local
```

Then set at least your Google subject claim in `.glovelly.dev.local`:

```bash
export DevelopmentSeeding__AdminGoogleSubject="your-google-subject-claim"
export DevelopmentSeeding__AdminEmail="you@example.com"
export DevelopmentSeeding__AdminDisplayName="Your Name"
export Email__Mode="Resend"
export Email__AccessRequests__FromAddress="access@example.com"
export Email__AccessRequests__FromDisplayName="Glovelly Access"
export Email__Invoices__FromAddress="invoices@example.com"
export Email__Invoices__FromDisplayName="Glovelly Invoices"
```

`run-dev.sh` sources this file automatically before starting the backend. The admin user is only seeded when no `ConnectionStrings:Glovelly` value is configured and Glovelly is using the in-memory development database.

The seeded user normally receives User Administrator permissions only. To explicitly bootstrap that user as a Super Administrator for one local run:

```bash
./run-dev.sh --super-admin
```

This uses the audited operator bootstrap in the same process as the ephemeral in-memory database. It requires the configured seeded Google subject, and refuses non-Development, staging, testing, or PostgreSQL environments. Restart without the option to return to the default User Administrator fixture. For a local PostgreSQL database, use the separate operator command described in the [authentication handbook](docs/engineering/authentication.md).

Keep secrets such as `Email__Resend__ApiKey` and `Mileage__GoogleRoutes__ApiKey` out of `.glovelly.dev.local`. Store those with `dotnet user-secrets` instead.

#### Finding your Google subject claim locally

If you do not already know your Google subject claim (`sub`), Glovelly exposes a development-only helper endpoint:

```text
http://localhost:5153/auth/debug/google-claims
```

Open that URL locally, sign in with the Google account you want to enrol, and Glovelly will return the raw Google claims as JSON before local user matching runs. Copy the `sub` value into `.glovelly.dev.local` as `DevelopmentSeeding__AdminGoogleSubject`.

There is also a second development-only endpoint at `http://localhost:5153/auth/debug/claims` which shows the claims on the current Glovelly application session after a user has been successfully matched and signed in.

### Google OIDC setup

Glovelly now requires Google sign-in before the SPA can call the API.

1. Create a Google OAuth client in Google Cloud as a `Web application`.
2. Add these authorised redirect URIs:
   - `http://localhost:5153/signin-oidc`
   - `https://localhost:7087/signin-oidc`
   - Your production callback, for example `https://your-domain/signin-oidc`
3. For local development, store the Google credentials with `dotnet user-secrets` from [backend/Glovelly.Api/Glovelly.Api.csproj](backend/Glovelly.Api/Glovelly.Api.csproj):

```bash
cd backend/Glovelly.Api
dotnet user-secrets set "Authentication:Google:ClientId" "your-client-id"
dotnet user-secrets set "Authentication:Google:ClientSecret" "your-client-secret"
dotnet user-secrets set "ConnectionStrings:Glovelly" "your-postgresql-connection-string"
dotnet user-secrets set "Email:Resend:ApiKey" "your-resend-api-key"
dotnet user-secrets set "Mileage:GoogleRoutes:ApiKey" "your-google-routes-api-key"
```

4. To make outbound email work locally with Resend, also add these non-secret values to `.glovelly.dev.local`:

```bash
export Email__Mode="Resend"
export Email__AccessRequests__FromAddress="access@example.com"
export Email__AccessRequests__FromDisplayName="Glovelly Access"
export Email__Invoices__FromAddress="invoices@example.com"
export Email__Invoices__FromDisplayName="Glovelly Invoices"
```

5. As an alternative, you can provide the same values via environment variables:
   - `Authentication__Google__ClientId`
   - `Authentication__Google__ClientSecret`
   - `ConnectionStrings__Glovelly`
   - `Email__Resend__ApiKey`
   - `Mileage__GoogleRoutes__ApiKey`
   - `Email__Mode`
   - `Email__AccessRequests__FromAddress`
   - `Email__AccessRequests__FromDisplayName`
   - `Email__Invoices__FromAddress`
   - `Email__Invoices__FromDisplayName`
   - `SetListChartRanking__Provider`
   - `SetListChartRanking__VertexAiProjectId`
   - `SetListChartRanking__VertexAiLocation`
    - `SetListChartRanking__VertexAiModel`
    - `SetListInterpretation__VertexAiProjectId`
    - `SetListInterpretation__VertexAiLocation`
    - `SetListInterpretation__VertexAiModel`
   - `ReceiptAnalysis__Enabled`
   - `ReceiptAnalysis__VertexAiProjectId`
   - `ReceiptAnalysis__VertexAiLocation`
   - `ReceiptAnalysis__VertexAiModel`

The frontend signs users in through `/auth/login`, the backend completes the Google OpenID Connect flow, and the app stores the session in a secure cookie before allowing access to `/clients`, `/gigs`, `/invoices`, and `/invoice-lines`.

### Vertex AI set list chart ranking

Set list chart matching uses deterministic ranking by default. To enable Gemini-backed contextual ranking locally, authenticate with Google Application Default Credentials and set the ranking provider values:

```bash
gcloud auth application-default login
cd backend/Glovelly.Api
dotnet user-secrets set "SetListChartRanking:Provider" "VertexAi"
dotnet user-secrets set "SetListChartRanking:VertexAiProjectId" "your-gcp-project-id"
dotnet user-secrets set "SetListChartRanking:VertexAiLocation" "eu"
dotnet user-secrets set "SetListChartRanking:VertexAiModel" "gemini-3.1-flash-lite"
```

The configured principal must be able to call Vertex AI, for example with `roles/aiplatform.user`. If any required Vertex AI setting is missing or `Provider` remains `Deterministic`, Glovelly uses the deterministic fallback and does not call Gemini.

### Vertex AI set-list interpretation

Set-list import interprets the complete selected Google Sheet layout with Vertex AI before locating forScore candidates. It has no deterministic row-parser fallback: if Vertex is unavailable or returns invalid output, the user can retry or author an empty draft from the retained worksheet grid. Authenticate locally with Application Default Credentials and configure:

```bash
gcloud auth application-default login
cd backend/Glovelly.Api
dotnet user-secrets set "SetListInterpretation:VertexAiProjectId" "your-gcp-project-id"
dotnet user-secrets set "SetListInterpretation:VertexAiLocation" "eu"
dotnet user-secrets set "SetListInterpretation:VertexAiModel" "gemini-3.1-flash-lite"
```

Optional limits are `SetListInterpretation:MaxRows`, `SetListInterpretation:MaxColumns`, `SetListInterpretation:MaxSourcePayloadBytes`, and `SetListInterpretation:SourceGridRetentionDays`. The Cloud Run runtime service account needs `roles/aiplatform.user`. Do not log worksheet grids, prompts, or model responses; they can contain personal and rehearsal information.

### Vertex AI receipt analysis

Receipt and intake AI analysis are disabled unless `ReceiptAnalysis:Enabled` is `true` and its Vertex project, location, and model are configured. The Cloud Run runtime service account needs `roles/aiplatform.user`. The same settings and shared provider budget serve receipt extraction, intake intent classification and gig extraction; calls consume permits separately. Ordinary URLs remain metadata-only, while a Google Doc can be read using optional user-authorised Docs access. Text, PDFs and accessible Google Docs can prepare reviewable gig import batches, never live gigs. Provider failure retains the source and allows manual preparation. Existing-receipt analysis presents suggestions without automatically changing expense values. Unified upload proactively attaches eligible validated receipts to the nearest visible, non-cancelled nearby gig according to **Automatic receipt application** in Settings (Manual only, High confidence default, or Medium confidence). Both application modes initialize independently high-confidence merchant/category; totals populate only when both total and GBP currency are High confidence. Foreign/unknown-currency totals remain review evidence without blocking attachment.

The capture journey is source type selection → unified upload → optional saved-attachment review. Upload stays open after saving and shows **Attached to [Gig]**, **Review attachment**, and **Done**, with non-blocking proximity guidance controlled by `QuickCapture:AmbiguityWindowDays`. Closing after attachment leaves it saved. Resources require explicit type/purpose/destination confirmation. URL processing infers metadata/type only; it does not read linked Google Docs/Sheets contents. One private unapplied source per user remains recoverable until replacement, discard, or successful application; successful receipt application promotes analysis to the existing attachment analysis model before removing its private row/blob. A tab-scoped ID and immutable source fingerprint distinguish replay from replacement. Draft invoice refresh obligations are durable and repaired by PDF retry independently of cleanup/events. See [Database](docs/engineering/database.md) for the staging-only consolidated-migration cutover.

To enable it locally, authenticate with Application Default Credentials and configure the receipt-analysis options with user secrets:

```bash
gcloud auth application-default login
cd backend/Glovelly.Api
dotnet user-secrets set "ReceiptAnalysis:Enabled" "true"
dotnet user-secrets set "ReceiptAnalysis:VertexAiProjectId" "your-gcp-project-id"
dotnet user-secrets set "ReceiptAnalysis:VertexAiLocation" "eu"
dotnet user-secrets set "ReceiptAnalysis:VertexAiModel" "gemini-3.1-flash-lite"
```

Optional limits can be configured with `ReceiptAnalysis:MaxFileSizeBytes`, `ReceiptAnalysis:Timeout`, `ReceiptAnalysis:PerUserPermitLimit`, and `ReceiptAnalysis:PerUserWindow`.
Gig import extraction uses at least 90 seconds per provider call (or the configured timeout if longer); receipt extraction and intent classification retain the configured timeout. Preparation logs include an intake identifier, elapsed time and safe failure category, never the source or provider response.

Do not enable provider request/response logging for receipt analysis. Operational logs contain only identifiers, configured model, outcome, elapsed time, and failure classification. Monitor Vertex usage and cost from the Google Cloud billing console before widening access or enabling automatic/background analysis.

### Google Routes mileage estimates

Glovelly can estimate gig mileage from the seller profile postcode to the gig location using Google Routes API. The API key is a secret and should be stored with `dotnet user-secrets` locally:

```bash
cd backend/Glovelly.Api
dotnet user-secrets set "Mileage:GoogleRoutes:ApiKey" "your-google-routes-api-key"
```

Non-secret local defaults are shown in `appsettings.Development.json`. In deployed environments, provide the key through Secret Manager or an equivalent secret-backed environment variable named `Mileage__GoogleRoutes__ApiKey`.

### Optional location map previews

Maps Static is separate from Routes mileage estimation. `Maps:GoogleStatic:Enabled` defaults to `false`; both `Maps:GoogleStatic:ApiKey` and `Maps:GoogleStatic:SigningSecret` must be valid for signed-URL issuance. Store them with `dotnet user-secrets` locally, not in repository files. The signing secret stays server-side; the restricted API key/signature appear in directly loaded Google image URLs by design. Missing/invalid/disabled configuration leaves core workflows and external Maps links usable, without unsigned fallback.

Both deployment environments use `MAPS_STATIC_ENABLED` (default false) and bind `glovelly-maps-static-api-key:latest` to `Maps__GoogleStatic__ApiKey` and `glovelly-maps-static-url-signing-secret:latest` to `Maps__GoogleStatic__SigningSecret`. Provision those secrets and runtime service-account access in each deployment project before deployment. Local development uses the same configuration keys in the API project's .NET user-secrets; no startup-time Secret Manager fetch is required. Secret bindings are merged, so explicitly remove obsolete Cloud Run bindings during credential retirement.

Eligible saved locations display automatically without per-record approval. Validate signed direct Google delivery and API/website restrictions on staging; require signatures and disable unsigned-request quota after verification. Google-side request caps bound actual usage; URL-issuance limits do not prevent replay and budget alerts are not spending caps. Production enablement requires resolving the pending provider privacy inquiry and applicable browser-storage requirements. See [Maps Static operations](docs/engineering/maps-static.md).

### Google Drive, Sheets and Calendar services

Authenticated users can connect optional Google services from the profile menu under `Services`:

- Google Drive requests `https://www.googleapis.com/auth/drive.file` and is used for publishing invoice PDFs.
- Google Sheets requests `https://www.googleapis.com/auth/spreadsheets.readonly` and is used for importing gig set lists from linked Google Sheet attachments.
- Google Calendar uses the app-created/calendar scopes documented in the handbook and syncs confirmed/completed gigs.

Drive and Sheets are separate OAuth journeys even though they reuse the same encrypted `GoogleConnection` token record internally. This keeps the more sensitive Sheets readonly scope out of the Drive publishing flow and makes local/staging service enablement easier to reason about. Google may require HTTPS-only OAuth clients for the Sheets readonly scope; local HTTP development can still use Drive without requesting Sheets.

Press `Ctrl+C` to stop both services.

## Docker

The repository includes a single multi-stage [Dockerfile](Dockerfile) that builds both services into one container image.

The container build:
- Builds the React frontend with Vite
- Publishes the ASP.NET Core backend and worker
- Copies the frontend build output into the backend `wwwroot`
- Serves both the API and frontend from the same ASP.NET Core process
- Includes the worker under `/app/worker` for Cloud Run Job command overrides

Build the image from the repo root:

```bash
docker build -t glovelly .
```

Run the container locally:

```bash
docker run --rm -p 8080:8080 glovelly
```

The app will be available at `http://localhost:8080`, with the frontend served from `/` and the API endpoints served from the same origin.

## CI

GitHub Actions runs the `Glovelly CI/CD` workflow on pushes to `main`, on pull requests, and on manual dispatch.

The workflow:
- Builds the React frontend, ASP.NET Core backend, and worker into a single Docker image
- Pushes the image to Google Artifact Registry for main and internal pull request runs
- Tags images with `latest` on the default branch and with a commit SHA tag for each build
- Injects Google Secret Manager secrets into Cloud Run, including `Authentication__Google__ClientId`, `Authentication__Google__ClientSecret`, and `ConnectionStrings__Glovelly`
- Injects the Resend API key into Cloud Run as `Email__Resend__ApiKey`
- Passes Vertex AI interpretation project/location/model variables and optional set-list chart-ranking variables; the runtime service account needs Vertex AI access for either feature
- Builds and validates `main` in staging. An owner-pushed version tag promotes the exact staging-tested image to production and publishes a GitHub Release after smoke tests pass.
- Configures `App__ReleaseVersion` only on tagged production deployments, enabling the signed-in version and **What's new** view. See the [deployment runbook](docs/engineering/deployment-pipeline.md#tagged-production-releases) for the release owner, activation switch, and release-state bucket settings.
- Deploys each internal pull request to the shared `glovelly-staging` Cloud Run service and comments the preview URL on the PR
- Deploys the Calendar sync, Business lifecycle, and intake preparation Cloud Run Jobs. Production deploys direct schedules; staging deploys one Scheduler trigger for the dispatcher, which launches jobs during shared [worker test sessions](docs/engineering/staging-worker-sessions.md). Provision staging IAM and storage before the first deployment. The intake job uses the same `ReceiptAnalysis` settings as the web service, and the scheduled job recovers persisted work after the interactive service scales down.

The image is published to the Google Artifact Registry image configured in `.github/workflows/main.yml`.

You can view workflow runs from the [Actions tab](https://github.com/alexhowgego/glovelly/actions/workflows/main.yml).

The handbook has separate GitHub Actions workflows:

- `Handbook validation` builds the DocFX site for pull requests that touch `docs/**`.
- `Publish handbook` builds the site from `main` and deploys `docs/_site` to GitHub Pages.
