#!/usr/bin/env bash
# Checks which changes needs-delivery-checks.sh selects.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
script="${root}/.github/scripts/needs-delivery-checks.sh"

# expect <true|false> <file>...
expect() {
  local expected="$1" actual
  shift
  actual="$(printf '%s\n' "$@" | bash "${script}")"
  if [[ "${actual}" != "${expected}" ]]; then
    echo "FAIL $*: expected ${expected}, got ${actual}" >&2
    exit 1
  fi
  echo "ok ${expected} $*"
}

# Each path must exist: a renamed file would otherwise leave the selection without notice.
delivery=(
  deploy/docker/Dockerfile
  deploy/windows/playup.ps1
  build/package-portable.sh
  .dockerignore
  .gitattributes
  .github/workflows/ci.yml
  .github/scripts/needs-delivery-checks.sh
  .github/scripts/verify-docker-stack.sh
  .github/scripts/verify-docker-restore.sh
  .github/scripts/verify-portable.ps1
  .config/dotnet-tools.json
  global.json
  NuGet.config
  Directory.Packages.props
  package.json
  package-lock.json
  src/PlayUp/web/package.json
  src/PlayUp/MyClub.PlayUp.Host/MyClub.PlayUp.Host.csproj
  src/PlayUp/MyClub.PlayUp.Host/Program.cs
  src/PlayUp/MyClub.PlayUp.Host/appsettings.Production.json
  src/PlayUp/MyClub.PlayUp.Host/Hosting/MediaStorageRootGuard.cs
  src/PlayUp/MyClub.PlayUp.Host/Health/PlayUpDatabaseHealthCheck.cs
  src/Media/MyClub.Media.Infrastructure/MyClub.Media.Infrastructure.csproj
  src/PlayUp/web/scripts/build-delivery.mjs
  src/PlayUp/web/vite.config.ts
)
for file in "${delivery[@]}"; do
  [[ -f "${root}/${file}" ]] || { echo "FAIL ${file} does not exist: update needs-delivery-checks.sh" >&2; exit 1; }
  expect true "${file}"
done
for folder in src/PlayUp/MyClub.PlayUp.Infrastructure src/Media/MyClub.Media.Infrastructure; do
  [[ -d "${root}/${folder}/Persistence/Migrations" ]] || { echo "FAIL no migrations in ${folder}" >&2; exit 1; }
  expect true "${folder}/Persistence/Migrations/20270101000000_Added.cs"
done

expect false src/PlayUp/web/src/main.tsx src/DesignSystem/web/src/index.ts
expect false README.md docs/guides/install-windows.md
expect false src/PlayUp/MyClub.PlayUp.Domain/Competitions/Competition.cs
expect false tests/MyClub.PlayUp.Host.Tests/MyClub.PlayUp.Host.Tests.csproj
expect false ""
# One delivery file is enough.
expect true README.md deploy/docker/compose.yml src/PlayUp/web/src/main.tsx
