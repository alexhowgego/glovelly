#!/usr/bin/env python3
"""Persist and reconcile the serialized production release attempt."""

import json
import os
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path


def run(*args, **kwargs):
    return subprocess.check_output(args, **kwargs)


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def read_json(url, headers, missing=False, data=None):
    try:
        with urllib.request.urlopen(urllib.request.Request(url, data, headers), timeout=30) as response:
            return json.load(response)
    except urllib.error.HTTPError as error:
        if missing and error.code == 404:
            return None
        raise


class AttemptStore:
    def __init__(self):
        bucket = urllib.parse.quote(os.environ["RELEASE_STATE_BUCKET"], safe="")
        require(bucket, "Configure RELEASE_STATE_BUCKET")
        self.path = f"/storage/v1/b/{bucket}/o"
        self.root = "https://storage.googleapis.com"
        self.headers = {"Authorization": f"Bearer {run('gcloud', 'auth', 'print-access-token').decode().strip()}"}

    def read(self):
        url = self.root + self.path + "/glovelly-production-release.json"
        metadata = read_json(url, self.headers, missing=True)
        if metadata is None:
            return None, "0"
        generation = metadata["generation"]
        return read_json(f"{url}?alt=media&generation={generation}", self.headers), generation

    def write(self, record, generation):
        query = urllib.parse.urlencode(dict(
            uploadType="media", name="glovelly-production-release.json", ifGenerationMatch=generation,
        ))
        read_json(f"{self.root}/upload{self.path}?{query}",
                  dict(self.headers, **{"Content-Type": "application/json"}),
                  data=json.dumps(record).encode())


def version(tag):
    return tuple(int(part) for part in tag[1:].split("."))


def check_tag(record):
    repo = os.environ["GITHUB_REPOSITORY"]
    remote = json.loads(run("gh", "api", f"repos/{repo}/git/ref/tags/{record['tag']}"))
    require(remote["object"]["sha"] == record["tag_object"], "Release tag moved")


def accept(store, current, generation, request):
    check_tag(request)
    if current and current["tag"] == request["tag"]:
        require(all(current[key] == request[key] for key in ("tag_object", "commit", "notes")),
                "Request differs from the accepted release")
        return current
    if current:
        require(current["phase"] == "published", "Complete the pending release before promoting another")
        require(version(request["tag"]) > version(current["tag"]), "Release version is stale")
    require(request["image"], "No eligible staging evidence for this commit")
    record = dict(request, phase="accepted", revision="")
    store.write(record, generation)
    return record


def publish(record):
    repo = os.environ["GITHUB_REPOSITORY"]
    tag = record["tag"]
    body = f"{record['notes']}\n\nSource: `{record['commit']}`\n\nImage: `{record['image']}`"
    headers = {
        "Authorization": f"Bearer {os.environ['GH_TOKEN']}",
        "Accept": "application/vnd.github+json",
    }
    root = f"https://api.github.com/repos/{repo}/releases"
    existing = read_json(f"{root}/tags/{tag}", headers, missing=True)
    if existing is None:
        payload = dict(tag_name=tag, name=f"Glovelly {tag}", body=body, draft=False, prerelease=False)
        existing = read_json(root, dict(headers, **{"Content-Type": "application/json"}), data=json.dumps(payload).encode())
    require(existing["body"] == body and not existing["draft"] and not existing["prerelease"],
            "Existing GitHub Release does not match the accepted release")


def main():
    store = AttemptStore()
    current, generation = store.read()
    action = sys.argv[1]
    if action == "accept":
        record = accept(store, current, generation, json.loads(Path(sys.argv[2]).read_text()))
        with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
            for key in ("tag", "image", "phase", "revision"):
                print(f"{key}={record[key]}", file=output)
        return
    require(current and current["tag"] == sys.argv[2], "Release attempt changed")
    check_tag(current)
    if action == "deployed":
        require(current["phase"] == "accepted", "Unexpected release state")
        store.write(dict(current, revision=sys.argv[3], phase="deployed"), generation)
    elif action == "publish":
        require(current["phase"] in ("deployed", "published") and current["revision"] == sys.argv[3],
                "Production revision does not match the release attempt")
        publish(current)
        if current["phase"] != "published":
            store.write(dict(current, phase="published"), generation)
    else:
        raise ValueError("Unknown release action")


if __name__ == "__main__":
    try:
        main()
    except (KeyError, OSError, ValueError, subprocess.CalledProcessError) as error:
        sys.exit(f"Release attempt failed: {error}")
