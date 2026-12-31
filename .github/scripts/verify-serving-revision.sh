#!/usr/bin/env bash
set -euo pipefail

service="$1"
region="$2"
image="$3"
expected_revision="${4:-}"

if [[ ! "$image" =~ ^([a-z0-9-]+-docker\.pkg\.dev)/([^@]+)@(sha256:[a-f0-9]{64})$ ]]; then
  printf 'Expected a digest-pinned Artifact Registry image; got %s.\n' "$image" >&2
  exit 1
fi
registry="${BASH_REMATCH[1]}"
repository="${BASH_REMATCH[2]}"
digest="${BASH_REMATCH[3]}"

if ! revision="$(
  gcloud run services describe "$service" --region "$region" --format json |
    jq -er '
      [.status.traffic[] | select(.percent > 0)]
      | select(length == 1 and .[0].percent == 100)
      | .[0].revisionName | select(type == "string" and length > 0)
    '
)"; then
  printf 'Could not verify a single revision serving 100%% of traffic for %s.\n' "$service" >&2
  exit 1
fi

if [[ -n "$expected_revision" && "$revision" != "$expected_revision" ]]; then
  echo "Expected serving revision $expected_revision; found $revision." >&2
  exit 1
fi

resolve_runtime_digest() {
  local token
  token="$(gcloud auth print-access-token)" || return
  curl --silent --show-error --fail --max-time 30 --config - \
    --header 'Accept: application/vnd.oci.image.index.v1+json, application/vnd.docker.distribution.manifest.list.v2+json' \
    "https://${registry}/v2/${repository}/manifests/${digest}" \
    <<< "header = \"Authorization: Bearer ${token}\"" |
    jq -er '
      select(.mediaType == "application/vnd.oci.image.index.v1+json" or
             .mediaType == "application/vnd.docker.distribution.manifest.list.v2+json")
      | [.manifests[] | select(.platform.os == "linux" and .platform.architecture == "amd64")]
      | select(length == 1)
      | .[0].digest | select(type == "string" and test("^sha256:[a-f0-9]{64}$"))
    '
}

details="$(gcloud run revisions describe "$revision" --region "$region" --format json)"
configured_image="$(jq -r '.spec.containers[0].image // empty' <<< "$details")"
reported_image="$(jq -r '.status.imageDigest // empty' <<< "$details")"
runtime_digest="$digest"

# Cloud Run reports the platform manifest digest when deployed from an image index.
if [[ "${reported_image##*@}" != "$digest" ]]; then
  if ! runtime_digest="$(resolve_runtime_digest)"; then
    printf 'Could not resolve a unique Linux/amd64 manifest for %s; revision %s reports %s.\n' \
      "$image" "$revision" "${reported_image:-no image digest}" >&2
    exit 1
  fi
fi

runtime_image="${registry}/${repository}@${runtime_digest}"
if [[ "${reported_image##*@}" != "$runtime_digest" ||
      ( "$configured_image" != "$image" && "$configured_image" != "$runtime_image" ) ]]; then
  printf 'Revision %s: expected %s (Linux/amd64: %s); configured %s, reported %s.\n' \
    "$revision" "$image" "$runtime_digest" "${configured_image:-no image}" "${reported_image:-no image digest}" >&2
  exit 1
fi

printf '%s\n' "$revision"
