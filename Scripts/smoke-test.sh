#!/usr/bin/env bash
set -euo pipefail

BASE_URL=${BASE_URL:-"http://192.168.100.63:5002"}
API_KEY=${API_KEY:-""}
BEARER=${BEARER:-""}

function http_code() {
  local method=$1
  local path=$2
  shift 2
  local headers=( )
  if [[ -n "$API_KEY" ]]; then
    headers+=("-H" "X-API-Key: $API_KEY")
  fi
  if [[ -n "$BEARER" ]]; then
    headers+=("-H" "Authorization: Bearer $BEARER")
  fi
  curl -s -o /dev/null -w "%{http_code}" -X "$method" "${BASE_URL}${path}" ${headers[@]:+"${headers[@]}"}
}

function check() {
  local name=$1
  local method=$2
  local path=$3
  local expect=$4

  local code
  code=$(http_code "$method" "$path") || code="ERR"
  printf "%-35s %s (expected %s)\n" "$name" "$code" "$expect"
}

echo "Base URL: $BASE_URL"
if [[ -n "$API_KEY" ]]; then echo "Using X-API-Key auth"; fi
if [[ -n "$BEARER" ]]; then echo "Using Bearer auth"; fi

# Swagger (should be 200 when running)
check "Swagger JSON" "GET" "/swagger/v1/swagger.json" "200"

# Protected endpoints should be 401 without auth
if [[ -z "$API_KEY" && -z "$BEARER" ]]; then
  check "Emails requires auth" "GET" "/api/emails" "401"
  check "Mobile accounts requires auth" "GET" "/api/mobile/accounts" "401"
else
  # With auth, expect 200 (adjust if endpoint requires additional params)
  check "Emails with auth" "GET" "/api/emails" "200"
  check "Mobile accounts with auth" "GET" "/api/mobile/accounts" "200"
fi

# Frontend basic pages (MVC app): success or redirect acceptable
check "Home index" "GET" "/" "200/302"
check "Auth login" "GET" "/Auth/Login" "200/302"

exit 0
