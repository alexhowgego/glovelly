#!/usr/bin/env bash
set -euo pipefail

base_url="${GLOVELLY_UAT_BASE_URL%/}"
expected="${GLOVELLY_UAT_EXPECTED_REVISION:?Expected a Cloud Run revision}"
actual="$(curl --fail --silent --show-error --max-time 30 "$base_url/app/metadata" | jq -er '.revision')"
if [[ "$actual" != "$expected" ]]; then
  printf 'Expected %s at the UAT URL, but it served %s.\n' "$expected" "$actual" >&2
  exit 1
fi
