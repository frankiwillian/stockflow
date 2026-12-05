#!/usr/bin/env bash
# What an evaluator does after `docker compose up -d --wait`: open the panel, log in and see the made-up data.
set -euo pipefail
web="http://127.0.0.1:${WEB_PORT:-8080}"
api="http://127.0.0.1:${API_PORT:-8081}"

fail() { echo "::error::$1"; exit 1; }

curl -fsS "$web/" | grep -q '<app-root>' || fail "The panel did not answer at $web."
curl -fsS "$web/produtos" | grep -q '<app-root>' || fail "A screen of the panel opened directly did not answer."
curl -fsS "$api/health/ready" | grep -Eq '"status": *"Healthy"' || fail "The Api is not ready: $(curl -sS "$api/health/ready")"
curl -fsS "$api/health/live" | grep -q '"Healthy"' || fail "The Api is not live."

# The login goes through the panel, like in the browser.
token=$(curl -fsS -H 'Content-Type: application/json' -X POST "$web/api/auth/login" \
  -d '{"userName":"gestor","password":"StockFlow-demo-2026"}' | sed -n 's/.*"accessToken":"\([^"]*\)".*/\1/p')
[ -n "$token" ] || fail "The test user could not log in through the panel."

stock=$(curl -fsS -H "Authorization: Bearer $token" "$web/api/reports/stock")
echo "$stock" | grep -q '"productCount":50' || fail "The demonstration data is not there: $stock"

# The panel of the image shows the test users, and no production build has their password.
docker compose exec -T web sh -c 'grep -qs StockFlow-demo /usr/share/nginx/html/*.js' \
  || fail "The panel of the image does not show the test users."

echo "The panel, the Api, the login and the demonstration data work."
