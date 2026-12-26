#!/usr/bin/env bash
# Downloads the PostgreSQL binaries for Windows (EDB zip), checks them and keeps bin, lib and share.
# Usage: get-postgresql-windows.sh <output folder>
set -euo pipefail

version="18.7-1"
sha256="ead0bbc27fb678fa24dcf86b738981323042abd073c744103bf7f3aed23f9a33"

if [[ $# -ne 1 ]]; then
  echo "Usage: $0 <output folder>" >&2
  exit 2
fi

out="$1"
work="$(mktemp -d)"
trap 'rm -rf "${work}"' EXIT

curl -sSfL --retry 3 -o "${work}/postgresql.zip" \
  "https://get.enterprisedb.com/postgresql/postgresql-${version}-windows-x64-binaries.zip"
actual="$(sha256sum "${work}/postgresql.zip" | cut -d ' ' -f 1)"
if [[ "${actual}" != "${sha256}" ]]; then
  echo "PostgreSQL ${version}: expected SHA-256 '${sha256}', got '${actual}'" >&2
  exit 1
fi

# Git Bash does not always have unzip: the tar of Windows also reads zip archives.
if command -v unzip >/dev/null; then
  unzip -q "${work}/postgresql.zip" 'pgsql/bin/*' 'pgsql/lib/*' 'pgsql/share/*' -d "${work}"
else
  "$(cygpath -u "${SYSTEMROOT}")/System32/tar.exe" -xf "$(cygpath -w "${work}/postgresql.zip")" \
    -C "$(cygpath -w "${work}")" pgsql/bin pgsql/lib pgsql/share
fi
mkdir -p "${out}"
cp -R "${work}/pgsql/bin" "${work}/pgsql/lib" "${work}/pgsql/share" "${out}/"

# The binaries need the Visual C++ runtime, which cannot be installed without administrator rights:
# the redistributable libraries of Visual Studio are placed beside them.
for library in vcruntime140.dll vcruntime140_1.dll msvcp140.dll; do
  if [[ ! -f "${out}/bin/${library}" ]]; then
    runtime="$(ls -d "/c/Program Files"*"/Microsoft Visual Studio/"*/*/VC/Redist/MSVC/*/x64/Microsoft.VC*.CRT 2>/dev/null | sort -V | tail -n 1)"
    cp "${runtime:?Visual C++ redistributable libraries not found: install Visual Studio Build Tools}/${library}" "${out}/bin/"
    echo "Added ${library} from ${runtime}"
  fi
done
