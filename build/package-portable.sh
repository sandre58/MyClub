#!/usr/bin/env bash
# Assembles the folder of a Play'Up version that runs without Docker or .NET.
# Usage: package-portable.sh <runtime identifier> <PostgreSQL folder> <output folder> [version]
# The PostgreSQL folder holds bin, lib and share. Needs: the .NET SDK, `dotnet tool restore`
# and a delivery build of the web client (`npm run build:delivery`).
set -euo pipefail

if [[ $# -lt 3 ]]; then
  echo "Usage: $0 <runtime identifier> <PostgreSQL folder> <output folder> [version]" >&2
  exit 2
fi

rid="$1"
postgres="$(cd "$2" && pwd)"
mkdir -p "$3"
out="$(cd "$3" && pwd)"
version="${4:-0.0.0}"
root="$(cd "$(dirname "$0")/.." && pwd)"
# Relative to the Host project, which also suits MSBuild on Windows.
web="${PLAYUP_WEB_DIST:-../web/dist}"

if [[ -n "$(ls -A "${out}")" ]]; then
  echo "${out} is not empty: files of an earlier version would remain" >&2
  exit 1
fi

cd "${root}"
dotnet publish src/PlayUp/MyClub.PlayUp.Host --configuration Release --runtime "${rid}" --self-contained \
  --output "${out}/app" -p:PlayUpWebDist="${web}" -p:Version="${version}"
bash build/build-migration-bundles.sh "${rid}" "${out}/app/bundles"
bash build/write-release-manifest.sh "${out}/app/release.json" "${version}"

mkdir -p "${out}/pgsql" "${out}/common"
cp -R "${postgres}/bin" "${postgres}/lib" "${postgres}/share" "${out}/pgsql/"
cp deploy/common/PlayUpBackup.psm1 "${out}/common/"
cp deploy/windows/playup.ps1 deploy/windows/playup.cmd "${out}/"
