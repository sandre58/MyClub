#!/usr/bin/env bash
# Builds one self-contained EF Core migration bundle per database context.
# Usage: build-migration-bundles.sh <runtime identifier> <output folder>
# Needs: the .NET SDK and `dotnet tool restore`.
set -euo pipefail

if [[ $# -ne 2 ]]; then
  echo "Usage: $0 <runtime identifier> <output folder>" >&2
  exit 2
fi

rid="$1"
mkdir -p "$2"
out="$(cd "$2" && pwd)"
root="$(cd "$(dirname "$0")/.." && pwd)"
suffix=""
[[ "${rid}" == win-* ]] && suffix=".exe"

# The tools run the Host startup code, which requires a connection string. Nothing connects to it.
export ConnectionStrings__PlayUp="Host=build.invalid;Database=unused"

cd "${root}"

dotnet restore src/PlayUp/MyClub.PlayUp.Host

# build_bundle <context> <project> <name>
build_bundle() {
  dotnet ef migrations bundle \
    --context "$1" \
    --project "$2" \
    --startup-project src/PlayUp/MyClub.PlayUp.Host \
    --configuration Release \
    --self-contained \
    --target-runtime "${rid}" \
    --output "${out}/$3${suffix}" \
    --force
}

build_bundle PlayUpDbContext src/PlayUp/MyClub.PlayUp.Infrastructure efbundle-playup
build_bundle MediaDbContext src/Media/MyClub.Media.Infrastructure efbundle-media
