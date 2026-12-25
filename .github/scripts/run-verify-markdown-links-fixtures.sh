#!/usr/bin/env bash
# Non-regression fixtures for verify-markdown-links.py.
# They are generated in a temporary repository so that broken links are never committed.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
VERIFY="$SCRIPT_DIR/verify-markdown-links.py"

FIXTURE="$(mktemp -d)"
trap 'rm -rf "$FIXTURE"' EXIT
git -C "$FIXTURE" init --quiet
mkdir -p "$FIXTURE/docs" "$FIXTURE/rules"
touch "$FIXTURE/docs/Guide.md" "$FIXTURE/docs/with space.md" "$FIXTURE/docs/logo(1).png"

echo "Fixture: valid and ignored links (expect exit 0)"
cat >"$FIXTURE/README.md" <<'MARKDOWN'
[file](docs/Guide.md) [anchor](docs/Guide.md#title) [directory](docs/) [root](/docs/Guide.md)
[encoded](docs/with%20space.md) [angle](<docs/with space.md>) ![parentheses](docs/logo(1).png "Logo")
[web](https://example.com/missing.md) [mail](mailto:a@example.com) [same page](#title)
`[inline code](missing.md)`
<img src="docs/logo(1).png">
[reference]: docs/Guide.md

```markdown
[fenced](missing.md)
```
MARKDOWN
echo '[up](../README.md)' >"$FIXTURE/rules/scoped.mdc"
python3 "$VERIFY" "$FIXTURE"

echo "Fixture: broken links (expect exit 1)"
cat >"$FIXTURE/README.md" <<'MARKDOWN'
[missing](docs/missing.md)
[wrong case](docs/guide.md)
![image](missing.png)
<a href="missing-html.md">html</a>
[reference]: missing-reference.md
MARKDOWN
echo '[rule](missing-rule.md)' >"$FIXTURE/rules/scoped.mdc"
set +e
output=$(python3 "$VERIFY" "$FIXTURE" 2>&1)
status=$?
set -e
if (( status != 1 )); then
  echo "ERROR: expected exit 1 for broken links, got $status" >&2
  echo "$output" >&2
  exit 1
fi
for expected in \
  'README.md:1: docs/missing.md' \
  'README.md:2: docs/guide.md' \
  'README.md:3: missing.png' \
  'README.md:4: missing-html.md' \
  'README.md:5: missing-reference.md' \
  'rules/scoped.mdc:1: missing-rule.md'; do
  if ! grep -qF "$expected" <<<"$output"; then
    echo "ERROR: output should list $expected" >&2
    echo "$output" >&2
    exit 1
  fi
done

echo "Fixtures OK"
