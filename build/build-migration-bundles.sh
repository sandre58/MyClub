#!/usr/bin/env bash
# Builds one EF Core migration bundle per database context. A bundle is self-contained,
# unless BUNDLE_SELF_CONTAINED=false: it then needs the ASP.NET Core runtime.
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

runtime_options=()
[[ "${BUNDLE_SELF_CONTAINED:-true}" == "false" ]] || runtime_options+=(--self-contained)

dotnet restore src/PlayUp/MyClub.PlayUp.Host

# build_bundle <context> <project> <name>
build_bundle() {
  dotnet ef migrations bundle \
    --context "$1" \
    --project "$2" \
    --startup-project src/PlayUp/MyClub.PlayUp.Host \
    --configuration Release \
    ${runtime_options[@]+"${runtime_options[@]}"} \
    --target-runtime "${rid}" \
    --output "${out}/$3${suffix}" \
    --force
}

build_bundle PlayUpDbContext src/PlayUp/MyClub.PlayUp.Infrastructure efbundle-playup
build_bundle MediaDbContext src/Media/MyClub.Media.Infrastructure efbundle-media
