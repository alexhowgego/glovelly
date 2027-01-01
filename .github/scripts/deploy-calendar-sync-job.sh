#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
source "${script_dir}/lib/cloud-run-jobs.sh"

require_env GCP_PROJECT_ID
require_env GCP_REGION
require_env IMAGE_URI
require_env DEPLOYMENT_NAME
require_env DEPLOYMENT_URL
require_env GCP_BUCKET_NAME
require_env GCP_CONNECTION_STRING_SECRET_ID
require_env GCP_CLOUD_RUN_SERVICE

job_name="${CALENDAR_SYNC_JOB_NAME:-${GCP_CLOUD_RUN_SERVICE}-calendar-sync}"
max_items="${CALENDAR_SYNC_MAX_ITEMS:-100}"
max_duration_seconds="${CALENDAR_SYNC_MAX_DURATION_SECONDS:-55}"
task_timeout="${CALENDAR_SYNC_TASK_TIMEOUT:-300s}"
runtime_service_account="${CALENDAR_SYNC_SERVICE_ACCOUNT:-$(default_runtime_service_account)}"

env_vars="$(common_worker_env_vars)"
secrets="$(common_worker_secrets)"

deploy_cloud_run_job \
  "$job_name" \
  dotnet \
  "worker/Glovelly.Worker.dll,calendar-sync,drain,--max-items,${max_items},--max-duration-seconds,${max_duration_seconds}" \
  "$runtime_service_account" \
  "$task_timeout" \
  "$env_vars" \
  "$secrets"

printf 'Deployed Calendar sync job %s.\n' "$job_name"
