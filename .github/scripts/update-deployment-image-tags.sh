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

tag_digest() {
  gcloud artifacts docker tags list "$package" \
    --filter="tag.basename()=$1" --format='value(version.basename())'
}

candidate_digest="$(tag_digest "$candidate_tag")"

if [[ "$action" == "protect" ]]; then
  if [[ -n "$candidate_digest" && "$candidate_digest" != "$digest" ]]; then
    # After promotion the two tags agree. A different digest means the last rollout is unfinished.
    deployed_digest="$(tag_digest "$deployed_tag")"
    if [[ "$candidate_digest" != "$deployed_digest" ]]; then
      printf '%s still protects %s. Finish or roll back that deployment before deploying %s.\n' \
        "$candidate_tag" "$candidate_digest" "$digest" >&2
      exit 1
    fi
  fi
  gcloud artifacts docker tags add "$image" "${package}:${candidate_tag}"
else
  if [[ "$candidate_digest" != "$digest" ]]; then
    printf '%s does not point to %s; refusing to move %s.\n' "$candidate_tag" "$digest" "$deployed_tag" >&2
    exit 1
  fi
  gcloud artifacts docker tags add "$image" "${package}:${deployed_tag}"
fi
