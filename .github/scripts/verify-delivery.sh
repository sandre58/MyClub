#!/usr/bin/env bash
# Publishes the Host with the delivery build of the web client, starts it in
# Production from the publish folder and checks what it serves.
# Needs: npm ci done, the Host built in Release, ConnectionStrings__PlayUp set.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
out="$(mktemp -d)"
url="http://127.0.0.1:5288"

# Another server on this port would be checked in place of the published Host.
if curl -s -o /dev/null "${url}"; then
  echo "${url} is already in use" >&2
  exit 1
fi

(cd "${root}/src/PlayUp/web" && npm run build:delivery)

dotnet publish "${root}/src/PlayUp/MyClub.PlayUp.Host/MyClub.PlayUp.Host.csproj" \
  --no-build --configuration Release --output "${out}" \
  -p:PlayUpWebDist="${root}/src/PlayUp/web/dist"

cd "${out}"
ASPNETCORE_ENVIRONMENT=Production Media__StorageRoot="${out}.media" \
  dotnet MyClub.PlayUp.Host.dll --urls "${url}" > "${out}.log" &
host_pid=$!
stop_host() {
  local status=$?
  kill "${host_pid}" 2>/dev/null || true
  wait "${host_pid}" 2>/dev/null || true
  cd "${root}"
  [[ ${status} -eq 0 ]] || cat "${out}.log" >&2
  rm -rf "${out}" "${out}.log" "${out}.media"
}
trap stop_host EXIT

for _ in $(seq 1 60); do
  curl -sf "${url}/health" > /dev/null && break
  kill -0 "${host_pid}" 2>/dev/null || { echo "Host stopped during startup" >&2; exit 1; }
  sleep 1
done

# expect <path> <status> <content type>
expect() {
  local actual
  actual="$(curl -s -o /dev/null -w '%{http_code} %{content_type}' "${url}$1")"
  if [[ "${actual}" != "$2 $3"* ]]; then
    echo "$1: expected '$2 $3', got '${actual}'" >&2
    exit 1
  fi
  echo "ok $1 -> ${actual}"
}

expect /health/ready 200 text/plain
expect / 200 text/html
expect /competitions/0199a0b0-0000-7000-8000-000000000000 200 text/html
expect /api/competitions 200 application/json
expect /api/unknown 404 application/problem+json
expect /assets/missing.js 404 application/problem+json
asset="$(basename "$(find wwwroot/assets -name '*.js' | head -n 1)")"
expect "/assets/${asset}" 200 text/javascript
