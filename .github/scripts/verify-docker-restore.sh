#!/usr/bin/env bash
# Restores a backup made by the portable package into a new Docker stack.
# Usage: verify-docker-restore.sh <backup>. Needs: Docker and pwsh. Never run it on a
# machine with a real installation: it deletes the production volumes.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
backup="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"

volumes="$(docker volume ls --format '{{.Name}}')"
if grep -q '^playup-prod-' <<< "${volumes}"; then
  echo "Play'Up production volumes exist: refusing to delete them" >&2
  exit 1
fi

data="$(mktemp -d)"
cleanup() {
  PLAYUP_DB_PASSWORD=unused docker compose --file "${root}/deploy/docker/compose.yml" --profile tools down --volumes >/dev/null 2>&1 || true
  rm -rf "${data}"
}
trap cleanup EXIT

pwsh -NoProfile -File "${root}/deploy/docker/playup.ps1" restore "${backup}" -Build -DataDirectory "${data}"
competitions="$(curl -sf http://127.0.0.1:5290/api/competitions)"
grep -q 'Portable check' <<< "${competitions}" || { echo "the portable backup did not restore" >&2; exit 1; }
[[ "$(docker exec playup-prod-app-1 find /data/media -maxdepth 1 -type f -name '*.png' | wc -l)" == "1" ]] ||
  { echo "the media file is missing" >&2; exit 1; }
echo "ok portable backup on Docker"
