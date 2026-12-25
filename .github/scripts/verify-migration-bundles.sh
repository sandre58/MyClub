#!/usr/bin/env bash
# Builds the migration bundles, then creates and updates a new database with them
# from a container that has no .NET.
# Needs: Docker, the .NET SDK, and a PostgreSQL 18 server reachable on 127.0.0.1.
# MYCLUB_BUNDLE_CHECK_SERVER holds its connection string without the database.
set -euo pipefail

: "${MYCLUB_BUNDLE_CHECK_SERVER:?set it to a connection string without Database}"

root="$(cd "$(dirname "$0")/../.." && pwd)"
out="$(mktemp -d)"
trap 'rm -rf "${out}"' EXIT
database="myclub_bundle_check_${RANDOM}"
connection="${MYCLUB_BUNDLE_CHECK_SERVER};Database=${database}"

(cd "${root}" && dotnet tool restore)
bash "${root}/build/build-migration-bundles.sh" linux-x64 "${out}"
chmod 755 "${out}"

# run_bundle <name> [migration]
run_bundle() {
  docker run --rm --network host --user "$(id -u)" \
    --env HOME=/tmp --env ConnectionStrings__PlayUp="${connection}" --workdir /tmp \
    --volume "${out}:/bundles:ro" --entrypoint "/bundles/$1" postgres:18 "${@:2}"
}

# first_migration <Infrastructure project>
first_migration() {
  find "${root}/$1/Persistence/Migrations" -name '*_*.cs' ! -name '*.Designer.cs' -printf '%f\n' |
    sort | head -n 1 | sed 's/\.cs$//'
}

# Create the database at the first migration, update it to the latest, then run again.
for context in "playup src/PlayUp/MyClub.PlayUp.Infrastructure" "media src/Media/MyClub.Media.Infrastructure"; do
  read -r name project <<< "${context}"
  run_bundle "efbundle-${name}" "$(first_migration "${project}")"
  run_bundle "efbundle-${name}"
  run_bundle "efbundle-${name}"
  echo "ok efbundle-${name}"
done
