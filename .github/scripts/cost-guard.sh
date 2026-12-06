#!/usr/bin/env bash
# Turns the demonstration off before the free quota of Container Apps ends, and on again in the next month (ADR 0015).
# The quota gives about 100 hours awake a month to the app (0.5 vCPU and 1 GiB) and 2 million requests: it stops at
# 80 hours or 1.6 million requests by default. A robot calling the Api could spend the requests before the hours.
set -euo pipefail
: "${RESOURCE_GROUP:?}" "${APP:?}"
limit=${LIMIT_HOURS:-80}
request_limit=${LIMIT_REQUESTS:-1600000}
start=$(date -u +%Y-%m-01T00:00:00Z)
# Without the end, the metrics cover only the first hour after the start.
now=$(date -u +%Y-%m-%dT%H:%M:%SZ)

id=$(az containerapp show -g "$RESOURCE_GROUP" -n "$APP" --query id -o tsv)
state=$(az containerapp show -g "$RESOURCE_GROUP" -n "$APP" --query 'tags."cost-guard"' -o tsv)

# The average of replicas in each hour is the part of the hour that it was awake: the app has one at most. If Azure
# leaves out the hours with no replica, nothing changes; if it counted a short visit as a whole hour, it would stop early.
hours=$(az monitor metrics list --resource "$id" --metric Replicas --aggregation Average --interval PT1H \
  --start-time "$start" --end-time "$now" --query 'value[0].timeseries[0].data[].average' -o tsv |
  awk '$1 != "" && $1 != "None" { total += $1 } END { printf "%.1f", total }')

requests=$(az monitor metrics list --resource "$id" --metric Requests --aggregation Total --interval PT1H \
  --start-time "$start" --end-time "$now" --query 'value[0].timeseries[].data[].total' -o tsv |
  awk '$1 != "" && $1 != "None" { total += $1 } END { printf "%d", total }')

over=$(awk -v hours="$hours" -v limit="$limit" -v requests="$requests" -v request_limit="$request_limit" \
  'BEGIN { print (hours >= limit || requests >= request_limit) ? "yes" : "no" }')
usage="$hours h de $limit h e $requests de $request_limit requisições"

if [ "$over" = yes ] && [ "$state" != stopped ]; then
  az containerapp ingress disable -g "$RESOURCE_GROUP" -n "$APP" -o none
  az containerapp update -g "$RESOURCE_GROUP" -n "$APP" --tags cost-guard=stopped -o none
  message="Desligada: $usage neste mês."
elif [ "$over" = no ] && [ "$state" = stopped ]; then
  az containerapp ingress enable -g "$RESOURCE_GROUP" -n "$APP" --type external --target-port 8080 --transport auto -o none
  az containerapp update -g "$RESOURCE_GROUP" -n "$APP" --tags cost-guard=on -o none
  message="Religada: o mês começou, $usage."
else
  message="Sem mudança: $usage, estado ${state:-on}."
fi

echo "$message"
[ -z "${GITHUB_STEP_SUMMARY:-}" ] || echo "$message" >> "$GITHUB_STEP_SUMMARY"
