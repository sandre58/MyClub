#!/usr/bin/env bash
# Tells whether a change can affect the installation of Play'Up: prints "true" or "false".
# Usage: git diff --name-only --no-renames <base> <head> | needs-delivery-checks.sh
# CI runs the Docker and Windows installation jobs of a pull request only for "true". A push to
# main always runs them, so a path missing here is caught before a release.
set -euo pipefail

result=false
while IFS= read -r file; do
  case "${file}" in
    # Packaging, installation scripts and the CI that checks them.
    deploy/* | build/* | .dockerignore | .gitattributes) result=true ;;
    .github/workflows/ci.yml) result=true ;;
    .github/scripts/needs-delivery-checks.sh) result=true ;;
    .github/scripts/verify-docker-*.sh | .github/scripts/verify-portable.ps1) result=true ;;
    # Tools, dependencies and build settings.
    .config/* | global.json | NuGet.config | Directory.*) result=true ;;
    package.json | */package.json | package-lock.json) result=true ;;
    # Test projects are not delivered.
    tests/*) ;;
    *.csproj) result=true ;;
    # Database, media files, startup and readiness of the Host.
    */Persistence/Migrations/*) result=true ;;
    src/Media/MyClub.Media.Infrastructure/*) result=true ;;
    src/PlayUp/MyClub.PlayUp.Host/Program.cs | src/PlayUp/MyClub.PlayUp.Host/appsettings*.json) result=true ;;
    src/PlayUp/MyClub.PlayUp.Host/Hosting/* | src/PlayUp/MyClub.PlayUp.Host/Health/*) result=true ;;
    # The delivery build of the web client.
    src/PlayUp/web/scripts/build-delivery.mjs | src/PlayUp/web/vite.config.ts) result=true ;;
  esac
done
echo "${result}"
