#!/usr/bin/env bash
set -euo pipefail

action="${1:-}"
environment="${2:-}"
image="${3:-}"
if [[ ! "$action" =~ ^(protect|promote)$ || ! "$environment" =~ ^(staging|production)$ || ! "$image" =~ ^[^@]+@sha256:[a-f0-9]{64}$ ]]; then
  printf 'Usage: %s <protect|promote> <staging|production> <image@sha256:digest>\n' "$0" >&2
  exit 1
fi

package="${image%@*}"
digest="${image##*@}"
deployed_tag="deployed-${environment}"
candidate_tag="${deployed_tag}-candidate"
tags="$(gcloud artifacts docker tags list "$package" --format=json)"

tag_version() {
  jq -r --arg suffix "/tags/$1" '.[] | select(.tag | endswith($suffix)) | .version' <<< "$tags"
}

point_tag_at_image() {
  local tag="$1" current_version="$2"
  if [[ -z "$current_version" ]]; then
    gcloud artifacts docker tags add "$image" "${package}:${tag}"
    return
  fi
  if [[ "${current_version##*/}" == "$digest" ]]; then
    return
  fi

  # The Docker CLI deletes and recreates existing tags; PATCH only needs Writer access.
  local package_resource="${current_version%/versions/*}"
  local tag_resource="${package_resource}/tags/${tag}"
  local payload token
  payload="$(jq -nc --arg name "$tag_resource" --arg version "${package_resource}/versions/${digest}" \
    '{name: $name, version: $version}')"
  token="$(gcloud auth print-access-token)"
  curl --silent --show-error --fail-with-body --max-time 30 --request PATCH \
    --config - --header 'Content-Type: application/json' --data "$payload" \
    "https://artifactregistry.googleapis.com/v1/${tag_resource}?updateMask=version" \
    <<< "header = \"Authorization: Bearer ${token}\""
}

candidate_version="$(tag_version "$candidate_tag")"
candidate_digest="${candidate_version##*/}"
deployed_version="$(tag_version "$deployed_tag")"
deployed_digest="${deployed_version##*/}"

if [[ "$action" == "protect" ]]; then
  if [[ -n "$candidate_digest" && "$candidate_digest" != "$digest" ]]; then
    # After promotion the two tags agree. A different digest means the last rollout is unfinished.
    if [[ "$candidate_digest" != "$deployed_digest" ]]; then
      printf '%s still protects %s. Finish or roll back that deployment before deploying %s.\n' \
        "$candidate_tag" "$candidate_digest" "$digest" >&2
      exit 1
    fi
  fi
  point_tag_at_image "$candidate_tag" "$candidate_version"
else
  if [[ "$candidate_digest" != "$digest" ]]; then
    printf '%s does not point to %s; refusing to move %s.\n' "$candidate_tag" "$digest" "$deployed_tag" >&2
    exit 1
  fi
  point_tag_at_image "$deployed_tag" "$deployed_version"
fi
