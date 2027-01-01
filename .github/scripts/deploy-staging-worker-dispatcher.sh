#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
source "${script_dir}/lib/cloud-run-jobs.sh"

for name in GCP_PROJECT_ID GCP_REGION IMAGE_URI GCP_CLOUD_RUN_SERVICE STAGING_SESSION_BUCKET STAGING_DISPATCH_CLAIMS_BUCKET; do
  require_env "$name"
done
[[ "$GCP_CLOUD_RUN_SERVICE" == glovelly-staging ]] || {
  echo 'The worker dispatcher is only deployed alongside glovelly-staging.' >&2
  exit 1
}

dispatcher="${GCP_CLOUD_RUN_SERVICE}-worker-dispatcher"
location="${GCP_SCHEDULER_LOCATION:-$GCP_REGION}"
calendar="${CALENDAR_SYNC_JOB_NAME:-${GCP_CLOUD_RUN_SERVICE}-calendar-sync}"
intake="${GCP_CLOUD_RUN_SERVICE}-intake-preparation"
lifecycle="${BUSINESS_LIFECYCLE_JOB_NAME:-${GCP_CLOUD_RUN_SERVICE}-business-lifecycle}"
[[ "$calendar" == glovelly-staging-* && "$lifecycle" == glovelly-staging-* ]] || {
  echo 'Dispatcher targets must be staging job names.' >&2
  exit 1
}

env_vars="ASPNETCORE_ENVIRONMENT=Staging,StagingDispatch__Project=${GCP_PROJECT_ID},StagingDispatch__Region=${GCP_REGION}"
env_vars+=",StagingDispatch__SchedulerJob=${dispatcher}"
env_vars+=",StagingDispatch__CalendarJob=${calendar},StagingDispatch__IntakeJob=${intake},StagingDispatch__LifecycleJob=${lifecycle}"
env_vars+=",StagingDispatch__SessionBucket=${STAGING_SESSION_BUCKET},StagingDispatch__ClaimsBucket=${STAGING_DISPATCH_CLAIMS_BUCKET}"

gcloud run deploy "$dispatcher" \
  --project "$GCP_PROJECT_ID" --region "$GCP_REGION" --image "$IMAGE_URI" \
  --command dotnet --args 'Glovelly.Api.dll,staging-worker-dispatcher,--urls,http://+:8080' \
  --service-account "glovelly-staging-dispatcher@${GCP_PROJECT_ID}.iam.gserviceaccount.com" \
  --no-allow-unauthenticated --invoker-iam-check --cpu-throttling \
  --min 0 --min-instances 0 --max 1 --timeout 90s --set-env-vars "$env_vars" --quiet

scheduler_identity="glovelly-staging-scheduler@${GCP_PROJECT_ID}.iam.gserviceaccount.com"
gcloud run services add-iam-policy-binding "$dispatcher" \
  --project "$GCP_PROJECT_ID" --region "$GCP_REGION" --quiet \
  --member "serviceAccount:${scheduler_identity}" --role roles/run.invoker

url="$(gcloud run services describe "$dispatcher" --project "$GCP_PROJECT_ID" --region "$GCP_REGION" --format='value(status.url)')"
: "${url:?Dispatcher has no service URL}"
upsert_scheduler_http_trigger "$dispatcher" "$location" '*/5 * * * *' 'Etc/UTC' "${url}/dispatch" \
  --oidc-service-account-email "$scheduler_identity" --oidc-token-audience "$url" \
  --attempt-deadline 90s --max-retry-attempts 0
