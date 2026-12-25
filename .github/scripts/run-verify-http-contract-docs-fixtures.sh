#!/usr/bin/env bash
# Non-regression fixtures for verify-http-contract-docs.py (no Host build).
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
VERIFY="$SCRIPT_DIR/verify-http-contract-docs.py"
FIXTURES="$SCRIPT_DIR/fixtures/http-contract-docs"

echo "Fixture: complete guide (expect exit 0)"
HTTP_CONTRACT_HOST_DIR="$FIXTURES/host-complete" \
  HTTP_CONTRACT_GUIDE="$FIXTURES/guide-complete.md" \
  python3 "$VERIFY"

echo "Fixture: missing route (expect exit 1)"
set +e
output=$(HTTP_CONTRACT_HOST_DIR="$FIXTURES/host-complete" \
  HTTP_CONTRACT_GUIDE="$FIXTURES/guide-missing-route.md" \
  python3 "$VERIFY" 2>&1)
status=$?
set -e
if (( status == 0 )); then
  echo "ERROR: expected non-zero exit for missing-route fixture" >&2
  exit 1
fi
if ! grep -q 'POST /items' <<<"$output"; then
  echo "ERROR: missing-route output should list POST /items" >&2
  echo "$output" >&2
  exit 1
fi

echo "Fixture: orphan guide entry (expect exit 1)"
set +e
output=$(HTTP_CONTRACT_HOST_DIR="$FIXTURES/host-complete" \
  HTTP_CONTRACT_GUIDE="$FIXTURES/guide-orphan-entry.md" \
  python3 "$VERIFY" 2>&1)
status=$?
set -e
if (( status == 0 )); then
  echo "ERROR: expected non-zero exit for orphan-entry fixture" >&2
  exit 1
fi
if ! grep -q 'DELETE /items' <<<"$output"; then
  echo "ERROR: orphan-entry output should list DELETE /items" >&2
  echo "$output" >&2
  exit 1
fi

echo "Fixture: MapGroup guard (expect exit 1)"
set +e
output=$(HTTP_CONTRACT_HOST_DIR="$FIXTURES/host-mapgroup" \
  HTTP_CONTRACT_GUIDE="$FIXTURES/guide-complete.md" \
  python3 "$VERIFY" 2>&1)
status=$?
set -e
if (( status == 0 )); then
  echo "ERROR: expected non-zero exit for MapGroup fixture" >&2
  exit 1
fi
if ! grep -q 'MapGroup' <<<"$output"; then
  echo "ERROR: MapGroup fixture output should mention MapGroup" >&2
  echo "$output" >&2
  exit 1
fi

echo "Fixture: non-literal path guard (expect exit 1)"
set +e
output=$(HTTP_CONTRACT_HOST_DIR="$FIXTURES/host-nonliteral" \
  HTTP_CONTRACT_GUIDE="$FIXTURES/guide-complete.md" \
  python3 "$VERIFY" 2>&1)
status=$?
set -e
if (( status == 0 )); then
  echo "ERROR: expected non-zero exit for non-literal path fixture" >&2
  exit 1
fi
if ! grep -q 'string literal path' <<<"$output"; then
  echo "ERROR: non-literal fixture output should mention string literal path" >&2
  echo "$output" >&2
  exit 1
fi

echo "Fixture: API group (expect exit 0)"
HTTP_CONTRACT_HOST_DIR="$FIXTURES/host-complete" \
  HTTP_CONTRACT_PROGRAM="$FIXTURES/program-api-group.cs" \
  HTTP_CONTRACT_GUIDE="$FIXTURES/guide-api-group.md" \
  python3 "$VERIFY"

echo "Fixture: unprefixed guide with the API group (expect exit 1)"
set +e
output=$(HTTP_CONTRACT_HOST_DIR="$FIXTURES/host-complete" \
  HTTP_CONTRACT_PROGRAM="$FIXTURES/program-api-group.cs" \
  HTTP_CONTRACT_GUIDE="$FIXTURES/guide-complete.md" \
  python3 "$VERIFY" 2>&1)
status=$?
set -e
if (( status == 0 )); then
  echo "ERROR: expected non-zero exit for unprefixed guide" >&2
  exit 1
fi
if ! grep -q 'GET /api/items' <<<"$output"; then
  echo "ERROR: unprefixed guide output should list GET /api/items" >&2
  echo "$output" >&2
  exit 1
fi

echo "Fixture: unknown group in Program.cs (expect exit 1)"
set +e
output=$(HTTP_CONTRACT_HOST_DIR="$FIXTURES/host-complete" \
  HTTP_CONTRACT_PROGRAM="$FIXTURES/program-other-group.cs" \
  HTTP_CONTRACT_GUIDE="$FIXTURES/guide-complete.md" \
  python3 "$VERIFY" 2>&1)
status=$?
set -e
if (( status == 0 )) || ! grep -q 'MapGroup' <<<"$output"; then
  echo "ERROR: expected the MapGroup guard for an unknown group" >&2
  echo "$output" >&2
  exit 1
fi

echo "Fixtures OK"