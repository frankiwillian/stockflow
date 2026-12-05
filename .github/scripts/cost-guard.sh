#!/usr/bin/env bash
# Turns the demonstration off before the free quota of Container Apps ends, and on again in the next month (ADR 0015).
# The quota gives about 100 hours awake a month to the app (0.5 vCPU and 1 GiB): it stops at 80 by default.
set -euo pipefail
: "${RESOURCE_GROUP:?}" "${APP:?}"
limit=${LIMIT_HOURS:-80}

id=$(az containerapp show -g "$RESOURCE_GROUP" -n "$APP" --query id -o tsv)
state=$(az containerapp show -g "$RESOURCE_GROUP" -n "$APP" --query 'tags."cost-guard"' -o tsv)

# The average of replicas in each hour is the part of the hour that it was awake: the app has one at most.
hours=$(az monitor metrics list --resource "$id" --metric Replicas --aggregation Average --interval PT1H \
  --start-time "$(date -u +%Y-%m-01T00:00:00Z)" --query 'value[0].timeseries[0].data[].average' -o tsv |
  awk '$1 != "" && $1 != "None" { total += $1 } END { printf "%.1f", total }')

over=$(awk -v hours="$hours" -v limit="$limit" 'BEGIN { print (hours >= limit) ? "yes" : "no" }')

if [ "$over" = yes ] && [ "$state" != stopped ]; then
  az containerapp ingress disable -g "$RESOURCE_GROUP" -n "$APP" -o none
  az containerapp update -g "$RESOURCE_GROUP" -n "$APP" --tags cost-guard=stopped -o none
  message="Desligada: $hours h acordada neste mês, o limite é $limit h."
elif [ "$over" = no ] && [ "$state" = stopped ]; then
  az containerapp ingress enable -g "$RESOURCE_GROUP" -n "$APP" --type external --target-port 8080 --transport auto -o none
  az containerapp update -g "$RESOURCE_GROUP" -n "$APP" --tags cost-guard=on -o none
  message="Religada: o mês começou, $hours h de $limit h."
else
  message="Sem mudança: $hours h de $limit h, estado ${state:-on}."
fi

echo "$message"
[ -z "${GITHUB_STEP_SUMMARY:-}" ] || echo "$message" >> "$GITHUB_STEP_SUMMARY"
