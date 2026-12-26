#!/usr/bin/env bash
# Assembles the folder of a released Docker stack: the Compose file, which names the image of the
# release, and the scripts.
# Usage: package-docker.sh <image> <output folder>
set -euo pipefail

if [[ $# -ne 2 ]]; then
  echo "Usage: $0 <image> <output folder>" >&2
  exit 2
fi

image="$1"
mkdir -p "$2"
out="$(cd "$2" && pwd)"
root="$(cd "$(dirname "$0")/.." && pwd)"

mkdir -p "${out}/docker" "${out}/common"
cp "${root}/deploy/docker/playup.ps1" "${root}/deploy/docker/playup.cmd" "${out}/docker/"
cp "${root}/deploy/common/PlayUpBackup.psm1" "${out}/common/"
sed "s|\${PLAYUP_IMAGE:-playup:local}|\${PLAYUP_IMAGE:-${image}}|" "${root}/deploy/docker/compose.yml" > "${out}/docker/compose.yml"

# Both services that run the application.
if [[ "$(grep -c -F "\${PLAYUP_IMAGE:-${image}}" "${out}/docker/compose.yml")" != "2" ]]; then
  echo "The image of compose.yml was not replaced" >&2
  exit 1
fi
