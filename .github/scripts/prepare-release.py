#!/usr/bin/env python3
"""Resolve a trusted tag request and its eligible staging evidence."""

import io
import json
import os
import re
import runpy
import subprocess
import sys
import zipfile
from pathlib import Path

changelog = runpy.run_path(str(Path(__file__).with_name("release-changelog.py")))
SHA = r"[0-9a-f]{40}"


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def command(*args):
    return subprocess.check_output(args)


def api(path, paginate=False):
    repo = os.environ["GITHUB_REPOSITORY"]
    args = ["gh", "api", f"repos/{repo}/{path}"]
    if paginate:
        args.extend(["--paginate", "--slurp"])
    return json.loads(command(*args))


def candidate(commit):
    pages = api(f"actions/workflows/main.yml/runs?branch=main&event=push&status=success&head_sha={commit}&per_page=100", True)
    candidates = []
    for page in pages:
        for run in page["workflow_runs"]:
            if run["head_sha"] != commit or run["path"] != ".github/workflows/main.yml":
                continue
            name = f"release-candidate-{run['run_attempt']}"
            artifacts = api(f"actions/runs/{run['id']}/artifacts?name={name}")["artifacts"]
            for artifact in artifacts:
                if artifact["expired"] or artifact["name"] != name:
                    continue
                archive = command("gh", "api", f"repos/{os.environ['GITHUB_REPOSITORY']}/actions/artifacts/{artifact['id']}/zip")
                with zipfile.ZipFile(io.BytesIO(archive)) as files:
                    evidence = json.loads(files.read("release-candidate.json"))
                require(
                    evidence["commit"] == commit
                    and evidence["run"] == str(run["id"])
                    and evidence["attempt"] == str(run["run_attempt"])
                    and re.fullmatch(r"[a-z][a-z0-9-]+", evidence["revision"])
                    and re.fullmatch(re.escape(os.environ["IMAGE_URI"]) + r"@sha256:[0-9a-f]{64}", evidence["image"]),
                    "Invalid staging evidence",
                )
                candidates.append(evidence["image"])
    require(len(set(candidates)) <= 1, "Staging evidence is ambiguous")
    return next(iter(candidates), None)


def main():
    require(os.environ["GITHUB_REF"] == "refs/heads/main", "Release controller must run from main")
    run_id = os.environ["REQUEST_RUN"]
    require(run_id.isdecimal(), "Invalid request run ID")
    run = api(f"actions/runs/{run_id}")
    owner = os.environ["RELEASE_OWNER_ID"]
    tag, commit = run["head_branch"], run["head_sha"]
    require(
        owner and str(run["actor"]["id"]) == owner and str(run["triggering_actor"]["id"]) == owner
        and run["event"] == "push" and run["conclusion"] == "success"
        and run["path"] == ".github/workflows/release-request.yml"
        and run["head_repository"]["full_name"] == os.environ["GITHUB_REPOSITORY"]
        and re.fullmatch(rf"v{changelog['VERSION']}", tag or "") and re.fullmatch(SHA, commit),
        "Not an authorised release tag request",
    )
    ref = f"refs/tags/{tag}"
    remote = api(f"git/ref/tags/{tag}")
    require(remote["ref"] == ref and remote["object"]["type"] == "tag", "Expected an annotated release tag")
    tag_object = remote["object"]["sha"]
    require(re.fullmatch(SHA, tag_object), "Invalid tag object")
    target = api(f"git/tags/{tag_object}")
    require(target["tag"] == tag and target["object"]["sha"] == commit and target["object"]["type"] == "commit",
            "Tag no longer refers to the requested commit")
    subprocess.run(["git", "merge-base", "--is-ancestor", commit, os.environ["GITHUB_SHA"]], check=True)
    request_source = command("git", "show", f"{commit}:.github/workflows/release-request.yml")
    require(request_source == Path(".github/workflows/release-request.yml").read_bytes(),
            "Tagged source does not use the trusted tag-only request protocol")
    notes = changelog["prepared_release"](command("git", "show", f"{commit}:CHANGELOG.md").decode(), tag)
    data = dict(tag=tag, tag_object=tag_object, commit=commit, notes=notes["notes"], image=candidate(commit))
    if data["image"] is None:
        print("No eligible staging evidence. This request can only resume an already accepted release.")
    else:
        print(f"Verified {tag} at {commit} with staging candidate {data['image']}.")
    Path(sys.argv[1]).write_text(json.dumps(data), encoding="utf-8")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError, KeyError, subprocess.CalledProcessError, zipfile.BadZipFile) as error:
        sys.exit(f"Release preparation failed: {error}")
