#!/usr/bin/env python3
"""Fail when a relative link in a Markdown file or Cursor rule targets a missing file.

External URLs and in-page anchors are not checked, nor is anything inside code.
"""

import posixpath
import re
import subprocess
import sys
from pathlib import Path
from urllib.parse import unquote

FENCE = re.compile(r"^[ \t>]*(`{3,}|~{3,})(.*)$")
CODE_SPAN = re.compile(r"(`+)(?:(?!\1).)+?\1")
# [text](target "title"), [text](<target with spaces>), with one level of parentheses in the target.
INLINE_LINK = re.compile(r"\]\(\s*(<[^<>]*>|(?:[^()\s]|\([^()\s]*\))+)")
# [label]: target (footnotes excluded).
REFERENCE_LINK = re.compile(r"^ {0,3}\[(?!\^)[^\]]+\]:\s*(<[^<>]*>|\S+)")
HTML_LINK = re.compile(r"<(?:a|img|source)\b[^>]*?\s(?:href|src|srcset)=\"([^\"\s]+)")
# A scheme (https:, mailto:) or a protocol-relative URL.
EXTERNAL = re.compile(r"^(?:[a-zA-Z][a-zA-Z0-9+.-]*:|//)")


def git(root: Path, *args: str) -> list[str]:
    output = subprocess.run(
        ["git", "-C", str(root), *args], check=True, capture_output=True, text=True
    ).stdout
    return [entry for entry in output.split("\0") if entry]


def links(text: str):
    """Yield (line number, target) for every link outside code."""
    fence = None
    for number, line in enumerate(text.splitlines(), start=1):
        match = FENCE.match(line)
        if fence:
            if match and match[1].startswith(fence) and not match[2].strip():
                fence = None
            continue
        if match:
            fence = match[1]
            continue
        line = CODE_SPAN.sub("``", line)
        for pattern in (INLINE_LINK, REFERENCE_LINK, HTML_LINK):
            for found in pattern.finditer(line):
                yield number, found[1].strip("<>")


def main() -> int:
    root = Path(sys.argv[1] if len(sys.argv) > 1 else ".").resolve()
    root = Path(subprocess.run(
        ["git", "-C", str(root), "rev-parse", "--show-toplevel"],
        check=True, capture_output=True, text=True,
    ).stdout.strip())

    # Git paths are case-sensitive on every OS, unlike the Windows and macOS file systems.
    # Untracked files count so the check can run before `git add`.
    files = {
        path
        for path in git(root, "ls-files", "-z", "--cached", "--others", "--exclude-standard")
        if (root / path).exists()
    }
    targets = set(files) | {"."}
    for path in files:
        while path := posixpath.dirname(path):
            targets.add(path)

    documents = sorted(path for path in files if path.endswith((".md", ".mdc")))
    broken = []
    for document in documents:
        for number, target in links((root / document).read_text(encoding="utf-8-sig")):
            if EXTERNAL.match(target):
                continue
            path = unquote(target.split("#", 1)[0].split("?", 1)[0])
            if not path:
                continue
            base = "" if path.startswith("/") else posixpath.dirname(document)
            if posixpath.normpath(posixpath.join(base, path.lstrip("/"))) not in targets:
                broken.append(f"{document}:{number}: {target}")

    if broken:
        print(f"Broken relative links ({len(broken)}):", file=sys.stderr)
        print("\n".join(broken), file=sys.stderr)
        return 1

    print(f"Relative links OK ({len(documents)} files).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
