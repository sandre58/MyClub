#!/usr/bin/env bash
# Builds the production image, then starts, checks, restarts and removes the stack.
# Needs: Docker and PowerShell (pwsh). Never run it on a machine with a real installation:
# it deletes the production volumes, and refuses to start when they exist.
# PLAYUP_STACK_DIR: the docker folder of a release archive, checked with the image it names
# instead of building one from the clone.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
stack="${PLAYUP_STACK_DIR:-${root}/deploy/docker}"
script="${stack}/playup.ps1"
build=(-Build)
[[ -z "${PLAYUP_STACK_DIR:-}" ]] || build=()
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
  PLAYUP_DB_PASSWORD=unused docker compose --file "${stack}/compose.yml" --profile tools down --volumes >/dev/null 2>&1 || true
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

playup start ${build[@]+"${build[@]}"}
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

# A backup restores the data it was taken from, and removes what was added since.
playup backup
backup="$(ls "${data}"/backups/playup-*.zip)"
curl -sf "${url}/health/ready" >/dev/null || fail "the application did not restart after the backup"
curl -sf -H 'Content-Type: application/json' -d '{"name":"Added after the backup"}' "${url}/api/competitions" >/dev/null
playup restore "${backup}"
competitions="$(curl -sf "${url}/api/competitions")"
grep -q 'Stack check' <<< "${competitions}" || fail "the restore lost the competition"
if grep -q 'Added after the backup' <<< "${competitions}"; then fail "the restore merged the data"; fi
curl -sf -o /dev/null "${url}/api/media/${media}/content" || fail "the restore lost the media file"

# A new installation takes the backup of another one.
docker compose --env-file "${data}/docker.env" --file "${stack}/compose.yml" --profile tools down --volumes >/dev/null 2>&1
rm "${data}/docker.env"
playup restore "${backup}"
curl -sf "${url}/api/competitions" | grep -q 'Stack check' || fail "the new installation has no competition"
curl -sf -o /dev/null "${url}/api/media/${media}/content" || fail "the new installation has no media file"

# A backup from a newer version is refused and changes nothing.
mkdir "${data}/newer" && (cd "${data}/newer" && unzip -q "${backup}" &&
  sed -i 's/"20261224102102_InitialPlayUp"/"99990101000000_FromANewerVersion"/' manifest.json && zip -qr ../newer.zip .)
if refusal="$(NO_COLOR=1 playup restore "${data}/newer.zip" 2>&1)"; then fail "a newer backup was restored"; fi
# The message is wrapped by PowerShell.
tr '\n|' '  ' <<< "${refusal}" | tr -s ' ' | grep -q 'is newer than the application' || fail "refused for another reason: ${refusal}"
curl -sf "${url}/health/ready" >/dev/null || fail "the refusal stopped the application"

# After an interrupted restore, only a restore is accepted.
echo "interrupted" > "${data}/restore-in-progress.txt"
if playup start >/dev/null 2>&1; then fail "start was accepted after an interrupted restore"; fi
playup restore "${backup}"
curl -sf -o /dev/null "${url}/api/media/${media}/content" || fail "the second restore lost the media file"

# start refuses a newer image without update (installed-release.json vs image version).
# Needs compose.build.yml; release archives ship only the pre-built image.
if [[ -z "${PLAYUP_STACK_DIR:-}" ]]; then
  playup stop
  docker rm playup-prod-app-1 playup-prod-postgres-1 >/dev/null
  PLAYUP_DB_PASSWORD="$(grep '^PLAYUP_DB_PASSWORD=' "${data}/docker.env" | cut -d= -f2-)" \
    docker compose --env-file "${data}/docker.env" --file "${stack}/compose.yml" --file "${stack}/compose.build.yml" \
    build --build-arg VERSION=9.9.9-start-guard app >/dev/null
  if refusal="$(NO_COLOR=1 playup start 2>&1)"; then fail "start upgraded without update"; fi
  tr '\n|' '  ' <<< "${refusal}" | tr -s ' ' | grep -q 'Run .update. instead of .start' || fail "start refused for another reason: ${refusal}"
  playup update ${build[@]+"${build[@]}"}
  curl -sf "${url}/health/ready" >/dev/null || fail "update did not recover after a refused start"
fi

playup update
curl -sf "${url}/api/competitions" | grep -q 'Stack check' || fail "the update lost the competition"
playup stop
# Handed to the Windows job, which must be able to restore it.
if [[ -n "${PLAYUP_BACKUP_OUTPUT:-}" ]]; then
  mkdir -p "${PLAYUP_BACKUP_OUTPUT}"
  cp "${backup}" "${PLAYUP_BACKUP_OUTPUT}/docker.zip"
fi
echo "ok production stack"
