#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
source "${script_dir}/lib/cloud-run-jobs.sh"

require_env GCP_PROJECT_ID
require_env GCP_REGION
require_env GCP_CLOUD_RUN_SERVICE

location="${GCP_SCHEDULER_LOCATION:-$GCP_REGION}"
calendar="${CALENDAR_SYNC_JOB_NAME:-${GCP_CLOUD_RUN_SERVICE}-calendar-sync}"
intake="${GCP_CLOUD_RUN_SERVICE}-intake-preparation"
lifecycle="${BUSINESS_LIFECYCLE_JOB_NAME:-${GCP_CLOUD_RUN_SERVICE}-business-lifecycle}"
runner="$(default_runtime_service_account)"
jobs_uri="https://${GCP_REGION}-run.googleapis.com/apis/run.googleapis.com/v1/namespaces/${GCP_PROJECT_ID}/jobs"
scope="https://www.googleapis.com/auth/cloud-platform"

upsert_scheduler_http_trigger "${CALENDAR_SYNC_SCHEDULER_NAME:-${calendar}-schedule}" "$location" \
  "${CALENDAR_SYNC_SCHEDULE:-*/5 * * * *}" "${CALENDAR_SYNC_TIME_ZONE:-Etc/UTC}" "${jobs_uri}/${calendar}:run" \
  --oauth-service-account-email "${CALENDAR_SYNC_SERVICE_ACCOUNT:-$runner}" --oauth-token-scope "$scope"
upsert_scheduler_http_trigger "${intake}-schedule" "$location" '*/5 * * * *' 'Etc/UTC' "${jobs_uri}/${intake}:run" \
  --oauth-service-account-email "$runner" --oauth-token-scope "$scope"
upsert_scheduler_http_trigger "${BUSINESS_LIFECYCLE_SCHEDULER_NAME:-${lifecycle}-schedule}" "$location" \
  "${BUSINESS_LIFECYCLE_SCHEDULE:-*/15 * * * *}" "${BUSINESS_LIFECYCLE_TIME_ZONE:-Etc/UTC}" "${jobs_uri}/${lifecycle}:run" \
  --oauth-service-account-email "${BUSINESS_LIFECYCLE_SERVICE_ACCOUNT:-$runner}" --oauth-token-scope "$scope"
