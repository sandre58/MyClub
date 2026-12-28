#!/usr/bin/env bash
# Usage: verify-pr-title.sh <title>
# A pull request title becomes the squash commit subject and a release note entry (cliff.toml).
set -euo pipefail

types='feat|fix|docs|style|refactor|perf|test|build|ci|chore|revert'
pattern="^(${types})(\([a-z0-9][a-z0-9._/-]*\))?!?: [^[:space:]]"

if [[ ! "${1:-}" =~ ${pattern} ]]; then
  echo "::error::The pull request title must follow Conventional Commits: 'type(scope): description'." >&2
  echo "Types: ${types//|/, }. The scope is optional and in lower case; '!' before ':' marks a breaking change." >&2
  echo "The [Zone] prefix is for issue titles only." >&2
  exit 1
fi
