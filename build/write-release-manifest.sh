#!/usr/bin/env bash
# Writes the release manifest: the version and the migrations this build knows.
# Usage: write-release-manifest.sh <output file> <version>
set -euo pipefail

if [[ $# -ne 2 ]]; then
  echo "Usage: $0 <output file> <version>" >&2
  exit 2
fi

root="$(cd "$(dirname "$0")/.." && pwd)"

# migrations <Infrastructure project>: the identifiers, as a JSON array.
migrations() {
  find "${root}/$1/Persistence/Migrations" -name '*_*.cs' ! -name '*.Designer.cs' -printf '%f\n' |
    sort | sed 's/\.cs$//; s/.*/"&"/' | paste -sd, - | sed 's/.*/[&]/'
}

playup="$(migrations src/PlayUp/MyClub.PlayUp.Infrastructure)"
media="$(migrations src/Media/MyClub.Media.Infrastructure)"
printf '{"version":"%s","migrations":{"playup":%s,"media":%s}}\n' "$2" "${playup}" "${media}" > "$1"
