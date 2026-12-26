#!/usr/bin/env bash
# Builds the production image, then starts, checks, restarts and removes the stack.
# Needs: Docker and PowerShell (pwsh). Never run it on a machine with a real installation:
# it deletes the production volumes, and refuses to start when they exist.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
script="${root}/deploy/docker/playup.ps1"
url="http://127.0.0.1:5290"

# Listed first: a failed listing must stop the script, not pass as "no volume".
volumes="$(docker volume ls --format '{{.Name}}')"
if grep -q '^playup-prod-' <<< "${volumes}"; then
  echo "Play'Up production volumes exist: refusing to delete them" >&2
  exit 1
fi

data="$(mktemp -d)"
cleanup() {
  local status=$?
  [[ ${status} -eq 0 ]] || docker logs playup-prod-app-1 >&2 || true
  PLAYUP_DB_PASSWORD=unused docker compose --file "${root}/deploy/docker/compose.yml" --profile tools down --volumes >/dev/null 2>&1 || true
  rm -rf "${data}"
}
trap cleanup EXIT

playup() {
  pwsh -NoProfile -File "${script}" "$@" -DataDirectory "${data}"
}

fail() {
  echo "$1" >&2
  exit 1
}

playup start -Build
curl -sf "${url}/health/ready" >/dev/null || fail "not ready"
curl -sf "${url}/" | grep -qi '<!doctype html>' || fail "the web client is not served"

[[ "$(docker port playup-prod-app-1)" == "8080/tcp -> 127.0.0.1:5290" ]] || fail "the application is not published on loopback only"
[[ -z "$(docker port playup-prod-postgres-1)" ]] || fail "PostgreSQL is published"

# A write to the database and one to the media volume.
curl -sf -H 'Content-Type: application/json' -d '{"name":"Stack check"}' "${url}/api/competitions" >/dev/null
base64 -d > "${data}/pixel.png" <<'PNG'
iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==
PNG
media="$(curl -sf -F "file=@${data}/pixel.png;type=image/png" "${url}/api/media" | grep -o '"id":"[^"]*"' | cut -d '"' -f 4)"

# Recreated containers keep the data.
playup stop
docker rm playup-prod-app-1 playup-prod-postgres-1 >/dev/null
playup start
curl -sf "${url}/api/competitions" | grep -q 'Stack check' || fail "the competition was lost"
curl -sf -o /dev/null "${url}/api/media/${media}/content" || fail "the media file was lost"
playup stop
echo "ok production stack"
