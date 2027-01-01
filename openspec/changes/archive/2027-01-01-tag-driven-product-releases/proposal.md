## Why

Glovelly currently deploys the app and API on qualifying merges to `main`, with no deliberate release boundary or curated record of what shipped. This maintenance pass is a natural point to adopt a versioned baseline and make production promotion an explicit decision.

## What Changes

- Keep a living root `CHANGELOG.md`, with reviewable `Unreleased` entries written as changes land and a version chosen by the release owner when preparing a release.
- Record `v1.0.0` at `c6ee3c4` as the adopted production baseline. Prepare `1.0.1` for the combined maintenance slice: staging worker test sessions, deployment image retention, dependency refreshes, and versioned releases.
- **BREAKING (deployment operations):** Remove automatic production deployment on merge and the untagged manual production route. An authorised stable tag on `main` is required to promote the exact image that passed staging UAT.
- Publish a GitHub Release from the tagged changelog section after production smoke passes. Show the running version and its notes in the signed-in app.

## Capabilities

### New Capabilities

- `tag-driven-product-releases`: Changelog, validated release tags, staging-tested image promotion, and GitHub publication.
- `product-release-information`: Signed-in version display and release notes tied to the running deployment.

### Modified Capabilities

None.

## Impact

GitHub Actions, GitHub tag and environment controls, Google Cloud identity and Artifact Registry retention, the deployment runbook, root changelog and agent guide, `/app/metadata`, and the signed-in footer. This change ships in the same PR as `staging-worker-test-sessions` without taking ownership of its implementation. The landing site, user guide, and handbook retain their independent publishing schedules.
