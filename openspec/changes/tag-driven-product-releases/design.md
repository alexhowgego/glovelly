## Context

The maintenance branch builds one app/API image and already passes its registry digest through deployment. It protects images for active deployments and uses shared staging for PRs and `main`. Production currently runs migrations, deploys the web service and worker jobs, configures direct worker schedules, and runs smoke tests. The signed-in footer already reads commit and timestamp metadata from `/app/metadata`.

## Goals / Non-Goals

**Goals:** Make release intent explicit, promote the tested bytes, keep notes in source control, and make the running release discoverable. Cut over in the same PR as the maintenance work.

**Non-Goals:** Maintenance branches, prerelease channels, independently versioned components, automated rollback, or changing public-site publishing schedules.

## Decisions

1. **Use a reviewed changelog and an annotated baseline.** Keep `Unreleased` above descending stable version sections, with a dated, nonempty section prepared before tagging. Document in `AGENTS.md` that agents draft and review notes alongside meaningful changes; do not derive the version from commit messages. Record `v1.0.0` at `c6ee3c4393edb1472a87945f5601726266c85493` as an adopted baseline, never as a release request. Use one parser to validate the contract and supply both publication and app notes.
2. **Produce release evidence in the existing `main` CI.** Include `CHANGELOG.md` in the workflow path filters. After staging deployment and UAT, a successful trusted `main` push run records the source SHA, registry digest, staging revision and run identity as an immutable candidate artifact. Guard the staging deploy-through-UAT interval against competing deployments, or reject evidence if the tested revision cannot be proved to have served throughout. PR runs and manual staging runs do not produce eligible evidence. Retain candidates and their digests for a documented release window; missing, expired or ambiguous evidence fails closed. If evidence needs regenerating, rerun staging validation explicitly on the same source before a first production attempt. This avoids rebuilding during promotion or trusting mutable image tags.
3. **Separate tag intent from trusted production execution.** A read-only tag request feeds an orchestrator controlled by `main`. Verify the original push event and authorised actor, resolve the actual tag to a commit reachable from `main`, match the top numbered section in that commit, and verify successful exact-source candidate evidence. A branch named like a version, the baseline, moved tags and arbitrary manual deployment inputs are ineligible. Use protected release tags and production environment restrictions; keep production federation bound to the trusted workflow and environment. Limit release-write permissions to publication. Do not accept a caller-supplied digest or broaden cloud trust to tag workflows.
4. **Serialize and pin production attempts.** Under one production concurrency boundary spanning migrations through smoke and publication, record the accepted version, tag target and digest durably before any production mutation. Reject older or conflicting versions and resume an incomplete release only with the original tuple, including after an artefact expires if the attempt record and image are still available. Keep the digest protected during recovery. Reuse existing deployment logic for migrations, service, workers and schedules. Verify the expected live revision in smoke; publish notes with source SHA and digest only on success. On retry, reconcile deployment and publication state before repeating steps; an existing matching Release is success, a conflict needs operator investigation. A GitHub Release alone cannot serve as the attempt record because database or Cloud Run changes can precede publication.
5. **Serve notes from the running build.** Package the parsed prepared version and its notes with the candidate. Set the active release version on the production revision, validate it against the packaged version, and expose it via `/app/metadata` with release notes restricted to signed-in access. Render an accessible **What's new** view from that same revision's notes with safe Markdown rendering. Staging and local builds continue to show build identity; an unversioned deployment does not guess. This avoids reading GitHub's latest release from the browser and works with a private repository.

## Risks / Trade-offs

- **Shared staging or cleanup invalidates evidence** → Require revision-bound UAT and retain release candidates long enough to promote them; stop if the exact tested digest is missing.
- **Failure after production changes but before publication** → Preserve the attempt record and report incomplete status. Resume the same release, or use the documented operator recovery procedure after checking migration compatibility. Do not treat an absent GitHub Release as evidence that production was untouched.
- **Operator controls vary by GitHub plan** → Verify tag restrictions, environment gating and cloud identity with a read-only rehearsal before enabling production. Do not substitute broader workflow credentials.

## Migration Plan

1. Confirm the existing serving baseline against the successful deployment run. Push the already-created `v1.0.0` baseline tag before activation; keep it excluded explicitly after activation.
2. Finish staging-worker verification, integrate the package updates, and prepare `1.0.1` notes from the actual combined diff. Rehearse release checks without production mutation.
3. Merge the combined PR; confirm the former production paths are disabled and the merge commit produces eligible staging evidence.
4. Push `v1.0.1` at that exact commit. Verify digest, production smoke, published notes, and the signed-in version and notes.
5. If recovery requires a previous image, follow the production runbook and check database compatibility before restoring traffic; do not move a release tag or re-enable merge deployments.

## Activation configuration

- Protect `v*` tags so only the release owner can create them and routine updates and deletions are blocked. Restrict the production environment to `main` and bind Google Cloud production access to the trusted release workflow and environment. The protected tag push is the approval; do not add a manual environment approval step.
- Store the release attempt record in a private Google Cloud Storage object. Reuse an existing private bucket only if write access can be scoped to the production release identity; otherwise provision a dedicated private bucket. Use generation preconditions when updating the record. Verify the effective storage and GitHub access controls during the read-only rehearsal before activation.
