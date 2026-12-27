#!/usr/bin/env bash
set -euo pipefail

script="$(cd "$(dirname "$0")" && pwd)/verify-pr-title.sh"

expect() {
  local expected=$1 title=$2 actual=accepted
  bash "${script}" "${title}" 2>/dev/null || actual=refused
  if [[ "${expected}" != "${actual}" ]]; then
    echo "FAIL '${title}': expected ${expected}, got ${actual}" >&2
    exit 1
  fi
  echo "ok ${expected}: '${title}'"
}

expect accepted "feat(design-system): add Button component"
expect accepted "docs: update README"
expect accepted "feat(host)!: serve the HTTP API under /api"
expect accepted "chore(deps-dev): bump jsdom from 30.1.3 to 31.3.0"
expect accepted "chore(deps): Bump the github-actions group with 2 updates"

expect refused ""
expect refused "Harmonise disabled opacity and control outlines"
expect refused "[Boundary] Remove Play'Up vocabulary from the design system"
expect refused "feature: add Button component"
expect refused "Feat: add Button component"
expect refused "feat:add Button component"
expect refused "feat(): add Button component"
expect refused "fix(ci): "
