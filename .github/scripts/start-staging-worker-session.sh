#!/usr/bin/env bash
set -euo pipefail

: "${STAGING_TEST_CI_TOKEN:?Missing staging worker session identity token}"
base_url="${1:?Missing staging deployment URL}"
minimum_minutes="${2:?Missing minimum remaining minutes}"

if [[ "$base_url" != https://* || ! "$minimum_minutes" =~ ^[1-9][0-9]?$ ]]; then
  echo 'Pass a staging HTTPS origin and a minimum duration in minutes.' >&2
  exit 2
fi

if ! response="$(curl --fail --silent --show-error --max-time 20 --request POST --config - \
  "${base_url%/}/app/staging-test-session/ci" <<< "header = \"Authorization: Bearer ${STAGING_TEST_CI_TOKEN}\"")"; then
  echo 'Could not open the staging worker session. Check staging rollout and CI identity configuration.' >&2
  exit 1
fi

python3 -c '
import datetime, json, sys
try:
    expiry = datetime.datetime.fromisoformat(json.load(sys.stdin)["expiresAt"])
    remaining = expiry - datetime.datetime.now(datetime.timezone.utc)
except (KeyError, TypeError, ValueError):
    sys.exit("Staging did not return a valid worker session expiry.")
if remaining < datetime.timedelta(minutes=int(sys.argv[1])):
    sys.exit(f"The existing worker session expires at {expiry.isoformat()}; run this suite after it expires.")
print(f"Staging worker session active until {expiry.isoformat()}.")
' "$minimum_minutes" <<< "$response"
