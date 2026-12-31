## 1. Changelog and baseline

- [ ] 1.1 Add the root changelog with `Unreleased` and the adopted `1.0.0` baseline; document agent-authored notes and owner-selected versioning in `AGENTS.md`.
- [ ] 1.2 Implement and verify shared changelog validation and extraction for canonical tags, dated nonempty sections, version mismatches and baseline exclusion.

## 2. Staging release evidence

- [ ] 2.1 Trigger `main` CI for changelog-only merges and preserve existing PR staging, documentation capture and worker-session behaviour.
- [ ] 2.2 Make staging evidence revision-bound across deployment and UAT; emit an immutable SHA/digest/revision/run record only for successful eligible runs.
- [ ] 2.3 Protect eligible digests for the documented release window and verify how exact-source staging validation can be repeated if a candidate expires.

## 3. Production release gate

- [ ] 3.1 Wire the read-only tag request to a trusted `main` workflow. Validate original event and actor, tag identity and reachability, changelog, and candidate provenance before allowing production access.
- [ ] 3.2 Configure owner-only `v*` creation, blocked updates/deletions, a `main`-only production environment without manual approval, and workflow-bound workload identity.
- [ ] 3.3 Configure a private Cloud Storage attempt record with production-release-only write access and generation preconditions. Serialize production from before migrations through publication; reject stale/conflicting requests and pin retries to the same digest.
- [ ] 3.4 Remove merge-triggered production and the untagged manual production option. Reuse migrations, app/API and worker deploys, schedule updates and smoke checks with the accepted digest.
- [ ] 3.5 Publish changelog-derived GitHub Release notes with the source SHA and digest only after revision-bound smoke passes. Verify retries and conflicts, including interruption after production mutation or publication.

## 4. In-app release information

- [ ] 4.1 Package the prepared version and notes in the candidate and expose the activated version from `/app/metadata`. Serve matching notes through authenticated access, keeping staging and local build metadata intact.
- [ ] 4.2 Add the footer version and accessible **What's new** view. Verify matching, missing and unversioned metadata, safe rendering and mobile/keyboard use; update the relevant UAT journey.

## 5. Rehearsal and cutover

- [ ] 5.1 Update the deployment runbook with baseline adoption, release preparation, candidate retention, retry and migration-aware recovery. Update the runtime setting references required by `AGENTS.md`.
- [ ] 5.2 Verify the baseline serving revision. Have the release owner push the existing baseline tag before activation. Rehearse validation without production access and verify the baseline, unauthorized and stale requests, and missing or mismatched candidates are rejected.
- [ ] 5.3 After staging-worker verification and dependency integration, prepare the `1.0.1` notes from the combined diff. Run `./verify.sh` and use Ubuntu CI for browser UAT.
- [ ] 5.4 After merge, confirm production did not run and the exact merge commit has eligible staging evidence. Have the release owner push `v1.0.1`; verify the production digest, smoke results, GitHub Release and signed-in notes.
