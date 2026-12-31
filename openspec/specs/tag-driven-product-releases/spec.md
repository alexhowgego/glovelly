# Tag-driven product releases

## Purpose

Use authorised version tags to promote the exact staging-tested build to production and publish traceable release notes.

## Requirements

### Requirement: Source-controlled changelog
Glovelly SHALL keep a root changelog with an `Unreleased` section for reviewable notes drafted as meaningful changes land, followed by stable version sections. The release owner SHALL choose the version and prepare its notes before tagging. The `1.0.0` section SHALL identify the adopted baseline at `c6ee3c4`.

#### Scenario: Maintenance notes become the first prospective release
- **WHEN** the maintenance slice is ready to release
- **THEN** the changelog contains a dated, nonempty `1.0.1` section reflecting the integrated changes, with `Unreleased` available for subsequent work.

### Requirement: Explicit release intent
Production promotion SHALL require an authorised push of a canonical stable `vMAJOR.MINOR.PATCH` tag, resolved to a commit reachable from `main`. A workflow controlled from `main` SHALL verify the original push, immutable tag identity, and match to the top numbered section of the tagged commit's changelog.

GitHub SHALL restrict `v*` tag creation to the release owner and block routine tag updates and deletions. The product release pipeline SHALL enter the production environment only from the trusted controller on `main`. The authorised tag push SHALL serve as approval without a second manual environment approval. Google Cloud identity isolation is tracked separately in GitHub issue #316.

#### Scenario: Establish the baseline
- **WHEN** `v1.0.0` is pushed or presented for retry
- **THEN** no production promotion or GitHub Release is started.

#### Scenario: Merge the cutover PR
- **WHEN** the combined maintenance and release change is merged to `main`
- **THEN** it can build and validate in staging without touching production.

#### Scenario: Reject invalid release intent
- **WHEN** the request is an untagged dispatch, unauthorised push, version-like branch, moved tag, tag outside `main`, or tag that disagrees with the changelog
- **THEN** it cannot reach production.

### Requirement: Promote the exact staging-tested candidate
Production SHALL use the immutable registry digest recorded by a successful trusted `main` run for the exact tagged commit, with evidence that staging UAT ran against the corresponding deployment. A changelog-only preparation merge SHALL qualify for that run.

#### Scenario: Promote a prepared release
- **WHEN** a valid tag is pushed for a commit with eligible evidence
- **THEN** production migrations, app/API and worker deployments use that same digest without rebuilding.

#### Scenario: Evidence is unavailable
- **WHEN** candidate evidence is missing, ambiguous, expired before acceptance, or from an unrelated run or staging revision
- **THEN** production remains untouched and the workflow reports why the candidate is ineligible.

### Requirement: Traceable publication and retry
Production release operations SHALL be serialized and retain the accepted version, commit and digest before production changes begin. Older or conflicting requests SHALL be rejected, and retries SHALL reuse the recorded candidate. GitHub Release publication SHALL occur only after production smoke succeeds, using the tagged changelog section with source commit and digest recorded.

The attempt record SHALL be stored in private Google Cloud Storage, using the existing deployer identity pending the IAM split in GitHub issue #316. Updating the record SHALL use a generation precondition so a stale writer cannot overwrite a newer attempt.

#### Scenario: Retry a partial release
- **WHEN** a release fails after acceptance or publication is interrupted
- **THEN** a retry reconciles the completed work for the same candidate without deploying different bytes or publishing duplicate notes.

#### Scenario: Smoke fails
- **WHEN** production smoke fails
- **THEN** the release is reported as incomplete and no GitHub Release is published.
