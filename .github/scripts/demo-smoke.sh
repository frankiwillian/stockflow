#!/usr/bin/env bash
# The image of the public demonstration (ADR 0016), after `docker compose up -d --wait`: the Api and the Worker in one
# container, with the memory of the free plan of Render and a database of its own. Its first start goes through what
# the first deploy does: the migrations, the test users and the made-up data.
set -euo pipefail
api="http://127.0.0.1:8090"
version=smoke-test
# The public defaults of docker-compose.yml.
password=StockFlow-local-2026

fail() { echo "::error::$1"; exit 1; }
running() { [ "$(docker inspect -f '{{.State.Running}}' stockflow-demo)" = true ]; }
# The pattern does not match the command lines of grep and bash, which also have it.
worker_pid() { docker exec stockflow-demo bash -c "grep -ls '[S]tockFlow.Worker.dll' /proc/[0-9]*/cmdline | cut -d/ -f3"; }
wait_for_worker() {
  for i in $(seq 1 30); do
    [ -n "$(worker_pid)" ] && return 0
    running || return 1
    sleep 2
  done
  return 1
}
# The Worker writes the JSON of Microsoft.Extensions.Logging, with the Category of each event, only when it reads its own
# appsettings.json. The Api writes the compact JSON of Serilog, without it.
worker_settings_read() { docker logs stockflow-demo 2>&1 | grep '"Category":"Microsoft.Hosting.Lifetime"' > /dev/null; }

docker build -f deploy/demo/Dockerfile --build-arg "VERSION=$version" -t stockflow-demo .
# A run that failed leaves its container behind.
docker rm -f stockflow-demo > /dev/null 2>&1 || true

network=$(docker inspect -f '{{range $name, $_ := .NetworkSettings.Networks}}{{$name}}{{end}}' "$(docker compose ps -q api)")
start=$(date +%s)
docker run -d --name stockflow-demo --network "$network" --memory 512m --memory-swap 512m -p 127.0.0.1:8090:8080 \
  -e ASPNETCORE_ENVIRONMENT=Demo -e DOTNET_ENVIRONMENT=Demo \
  -e "ConnectionStrings__SqlServer=Server=sqlserver,1433;Database=StockFlowOnline;User Id=sa;Password=$password;TrustServerCertificate=True" \
  -e "ConnectionStrings__RabbitMQ=amqp://stockflow:$password@rabbitmq:5672/" \
  -e "ConnectionStrings__Redis=redis:6379,password=$password" \
  -e "Jwt__Key=$(openssl rand -base64 48)" \
  stockflow-demo > /dev/null

for i in $(seq 1 60); do
  curl -fsS "$api/health/live" > /dev/null 2>&1 && break
  running || fail "The container of the demonstration stopped while starting."
  sleep 5
done
curl -fsS "$api/health/live" | grep -q '"Healthy"' || fail "The Api of the demonstration did not start."
echo "Primeira partida da imagem da demonstração, sem limite de CPU: $(( $(date +%s) - start )) s" >> "${GITHUB_STEP_SUMMARY:-/dev/null}"

# The deploy waits for the version that it published.
[ "$(curl -fsS -o /dev/null -w '%header{x-stockflow-version}' "$api/health/live")" = "$version" ] \
  || fail "The Api of the demonstration does not send the version of its image."

# The Worker starts after the Api answers, with its own settings.
wait_for_worker || fail "The Worker of the demonstration did not start."
for i in $(seq 1 30); do
  worker_settings_read && break
  sleep 2
done
worker_settings_read || fail "The Worker of the demonstration did not read its own settings."

token=$(curl -fsS -H 'Content-Type: application/json' -X POST "$api/api/auth/login" \
  -d '{"userName":"gestor","password":"StockFlow-demo-2026"}' | sed -n 's/.*"accessToken":"\([^"]*\)".*/\1/p')
[ -n "$token" ] || fail "The test user could not log in to the demonstration."
curl -fsS -H "Authorization: Bearer $token" "$api/api/reports/stock" | grep -q '"productCount":50' \
  || fail "The demonstration has no made-up data."

# A process that dies takes the container with it, so Render starts it again.
docker exec stockflow-demo kill -KILL "$(worker_pid)"
for i in $(seq 1 30); do
  running || break
  sleep 2
done
running && fail "The Worker died, and the container kept running without it."

# Render stops the container with SIGTERM at each sleep and each deploy, and kills it 30 s later. Both processes stop
# before that: the container ends with the code of SIGTERM (143), and not with the one of SIGKILL (137).
docker start stockflow-demo > /dev/null
wait_for_worker || fail "The demonstration did not start again."
docker stop -t 30 stockflow-demo > /dev/null
code=$(docker inspect -f '{{.State.ExitCode}}' stockflow-demo)
[ "$code" = 143 ] || fail "The demonstration did not stop by itself when asked (exit code $code)."

echo "The image of the demonstration starts, has the made-up data and stops when a process dies or when asked."
