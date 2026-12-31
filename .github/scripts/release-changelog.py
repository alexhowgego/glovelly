#!/usr/bin/env python3
"""Validate the changelog and emit the prepared product release as JSON."""

import argparse
import datetime
import json
import re
from pathlib import Path


VERSION = r"(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)"
HEADING = re.compile(rf"## \[({VERSION})\] - (\d{{4}}-\d{{2}}-\d{{2}})")
BASELINE = "1.0.0"


def prepared_release(text, tag=None):
    sections = re.split(r"(?m)(?=^## )", text)
    if len(sections) < 3 or sections[1].splitlines()[0] != "## [Unreleased]":
        raise ValueError("Expected Unreleased above the numbered releases")

    previous_version = None
    prepared = None
    for section in sections[2:]:
        heading, _, body = section.partition("\n")
        match = HEADING.fullmatch(heading)
        if not match or not body.strip():
            raise ValueError(f"Invalid or empty release section: {heading}")
        version, date = match.groups()
        datetime.date.fromisoformat(date)
        version_parts = tuple(map(int, version.split(".")))
        if previous_version is not None and version_parts >= previous_version:
            raise ValueError("Numbered sections must be in strictly descending order")
        previous_version = version_parts
        if prepared is None:
            prepared = {"version": f"v{version}", "notes": body.strip()}

    if tag is not None:
        if not re.fullmatch(rf"v{VERSION}", tag) or tag == f"v{BASELINE}":
            raise ValueError("Expected a canonical non-baseline release tag")
        if tag != prepared["version"]:
            raise ValueError("Tag does not match the top numbered changelog section")
    return None if prepared["version"] == f"v{BASELINE}" else prepared


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("changelog", type=Path)
    parser.add_argument("--tag")
    args = parser.parse_args()
    try:
        print(json.dumps(prepared_release(args.changelog.read_text(encoding="utf-8"), args.tag)))
    except (OSError, ValueError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
