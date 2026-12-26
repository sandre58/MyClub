#!/usr/bin/env bash
# Mirrors Test-CandidateIntroducesMigrationsBeyondPrevious in verify-portable.ps1.
set -euo pipefail

root="$(cd "$(dirname "$0")" && pwd)"
fixtures="${root}/fixtures/verify-portable-migration-gate"

candidate_introduces_beyond_previous() {
  local candidate=$1 previous=$2
  python3 - "$candidate" "$previous" <<'PY'
import json, sys

def load(path):
    with open(path) as f:
        return json.load(f)

candidate, previous = load(sys.argv[1]), load(sys.argv[2])
for context in ("playup", "media"):
    known = set(previous["migrations"].get(context, []))
    for migration in candidate["migrations"].get(context, []):
        if migration not in known:
            print("true")
            raise SystemExit(0)
print("false")
PY
}

assert_eq() {
  local label=$1 expected=$2 actual=$3
  if [[ "${expected}" != "${actual}" ]]; then
    echo "FAIL ${label}: expected ${expected}, got ${actual}" >&2
    exit 1
  fi
  echo "ok ${label}"
}

previous="${fixtures}/previous-app-release.json"
same="${fixtures}/candidate-same-migrations-app-release.json"
extra="${fixtures}/candidate-extra-migration-app-release.json"

assert_eq "same migrations" "false" "$(candidate_introduces_beyond_previous "${same}" "${previous}")"
assert_eq "extra playup migration" "true" "$(candidate_introduces_beyond_previous "${extra}" "${previous}")"

echo 'ok verify-portable migration gate fixtures'