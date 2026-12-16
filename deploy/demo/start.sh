#!/bin/bash
# The public demonstration (ADR 0016): the Api and the Worker in one container, because the free plan of Render has no
# background worker. When one of them ends, the other is stopped and the container ends, so Render starts it again.
set -uo pipefail

# Each process has its own limit, so the two fit in the 512 MB of the plan. Without it, each one takes 75% of the
# memory of the container for its heap (hexadecimal, in bytes).
api_heap_limit="${STOCKFLOW_API_HEAP_LIMIT:-0xC800000}"       # 200 MB
worker_heap_limit="${STOCKFLOW_WORKER_HEAP_LIMIT:-0x6400000}" # 100 MB

# Render sends SIGTERM and kills the container 30 s later: each process has 25 s to finish what it is doing.
export DOTNET_SHUTDOWNTIMEOUTSECONDS="${DOTNET_SHUTDOWNTIMEOUTSECONDS:-25}"

pids=()
stopping=false
stop() {
    # Both processes get the signal at once.
    stopping=true
    if [ ${#pids[@]} -gt 0 ]; then
        kill -TERM "${pids[@]}" 2>/dev/null
    fi
}
trap stop TERM INT

DOTNET_GCHeapHardLimit="$api_heap_limit" dotnet /app/StockFlow.Api.dll &
api=$!
pids+=("$api")

# The Worker waits for the Api, which applies the migrations and loads the made-up data. On 0.1 CPU, starting both
# at once would also make the first visitor wait longer. The image has no curl: bash asks /health/live itself.
until bash -c "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /health/live HTTP/1.0\r\n\r\n' >&3 && head -1 <&3 | grep -q ' 200 '" 2>/dev/null; do
    if ! kill -0 "$api" 2>/dev/null; then
        wait "$api"
        exit $?
    fi
    sleep 1
done

# A stop that came just as the Api answered: the Worker does not start.
if [ "$stopping" = true ]; then
    wait "$api"
    exit $?
fi

# The Worker reads its own settings in /worker, and not the ones of the Api in the current folder. On the 0.1 CPU it
# gives way to the Api, which is answering the visitor that woke the service up.
DOTNET_CONTENTROOT=/worker DOTNET_GCHeapHardLimit="$worker_heap_limit" nice -n 10 dotnet /worker/StockFlow.Worker.dll &
pids+=("$!")

wait -n -p ended "${pids[@]}"
status=$?
# Render starts the container again, and its log says why. A stop asked by Render ends no process here.
if [ -n "${ended:-}" ]; then
    name=$([ "$ended" = "$api" ] && echo Api || echo Worker)
    echo "stockflow-demo: the $name ended with code $status, so the container stops." >&2
fi
stop
wait
exit "$status"
