#!/usr/bin/env python3
"""Verify Host routes are documented in docs/guides/http-api-contract.md."""

from __future__ import annotations

import os
import re
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
HOST_ENDPOINTS_DIR = REPO_ROOT / "src/PlayUp/MyClub.PlayUp.Host/Endpoints"
PROGRAM_CS = REPO_ROOT / "src/PlayUp/MyClub.PlayUp.Host/Program.cs"
GUIDE = REPO_ROOT / "docs/guides/http-api-contract.md"

MAP_METHOD_TO_HTTP = {
    "MapGet": "GET",
    "MapPost": "POST",
    "MapPut": "PUT",
    "MapDelete": "DELETE",
    "MapPatch": "PATCH",
    "MapMethods": None,
    "MapHealthChecks": "GET",
}

MAP_CALL_RE = re.compile(
    r"\.(MapGet|MapPost|MapPut|MapDelete|MapPatch|MapMethods|MapHealthChecks)\s*\(",
    re.MULTILINE,
)

ROUTE_LITERAL_RE = re.compile(
    r'^\s*"([^"]+)"\s*,',
    re.MULTILINE,
)

PARAM_SEGMENT_RE = re.compile(r"\{[^}]+\}")

HEADING_ROUTE_RE = re.compile(
    r"^#{2,4}\s+`(?P<method>GET|POST|PUT|DELETE|PATCH)\s+(?P<path>[^`]+)`",
    re.MULTILINE,
)

BULLET_ROUTE_RE = re.compile(
    r"^- `(?P<method>GET|POST|PUT|DELETE|PATCH)\s+(?P<path>[^`]+)`",
    re.MULTILINE,
)

HEALTH_TABLE_RE = re.compile(
    r"^\|\s*`(?P<method>GET|POST|PUT|DELETE|PATCH)\s+(?P<path>[^`]+)`\s*\|",
    re.MULTILINE,
)

LOCALE_SKELETON_MARKER = "Locale non-destructive skeleton edits"

# The only route group the script understands: Program.cs maps the endpoint files on it.
API_GROUP_CALL = "app.MapGroup(ApiRoutes.Prefix)"
API_PREFIX = "/api"


def normalize_path(path: str) -> str:
    path = re.sub(r":\w+", "", path)
    return PARAM_SEGMENT_RE.sub("{}", path)


def route_key(method: str, path: str) -> str:
    return f"{method.upper()} {normalize_path(path)}"


def extract_routes_from_source(path: Path, text: str, is_program: bool = False) -> list[tuple[str, str, str]]:
    scanned = text.replace(API_GROUP_CALL, "") if is_program else text
    if "MapGroup" in scanned:
        print(f"ERROR: MapGroup found in {path.relative_to(REPO_ROOT)}; update verify-http-contract-docs.py", file=sys.stderr)
        sys.exit(1)

    routes: list[tuple[str, str, str]] = []
    for match in MAP_CALL_RE.finditer(text):
        map_method = match.group(1)
        http_method = MAP_METHOD_TO_HTTP.get(map_method)
        if http_method is None:
            print(
                f"ERROR: {map_method} in {path.relative_to(REPO_ROOT)}; update verify-http-contract-docs.py",
                file=sys.stderr,
            )
            sys.exit(1)

        after = text[match.end() :]
        route_match = ROUTE_LITERAL_RE.search(after)
        if not route_match:
            print(
                f"ERROR: {map_method} in {path.relative_to(REPO_ROOT)} is not followed by a string literal path; "
                "update verify-http-contract-docs.py",
                file=sys.stderr,
            )
            sys.exit(1)

        route_path = route_match.group(1)
        rel = str(path.relative_to(REPO_ROOT))
        routes.append((http_method, route_path, rel))

    return routes


def collect_host_routes(host_dir: Path | None = None, program: Path | None = None) -> dict[str, str]:
    host_dir = host_dir or HOST_ENDPOINTS_DIR

    if program is None and host_dir == HOST_ENDPOINTS_DIR:
        program = PROGRAM_CS

    by_key: dict[str, str] = {}
    sources = sorted(host_dir.glob("*.cs"))
    prefix = ""
    if program is not None and program.exists():
        sources.append(program)
        if API_GROUP_CALL in program.read_text(encoding="utf-8"):
            prefix = API_PREFIX

    for source in sources:
        text = source.read_text(encoding="utf-8")
        # Routes declared in Program.cs itself (health probes) are outside the API group.
        source_prefix = "" if source == program else prefix
        for http_method, route_path, rel in extract_routes_from_source(source, text, source == program):
            key = route_key(http_method, source_prefix + route_path)
            by_key[key] = rel

    return by_key


def extract_locale_skeleton_bullets(guide_text: str) -> set[str]:
    marker_idx = guide_text.find(LOCALE_SKELETON_MARKER)
    if marker_idx < 0:
        return set()

    rest = guide_text[marker_idx:]
    end = rest.find("\n\n", rest.find("\n") + 1)
    if end < 0:
        section = rest
    else:
        next_blank = rest.find("\n\n", len(LOCALE_SKELETON_MARKER))
        section_end = rest.find("\n\n`", next_blank + 2) if next_blank >= 0 else -1
        if section_end < 0:
            section_end = rest.find("\n\nStage hub", next_blank + 2) if next_blank >= 0 else len(rest)
        section = rest[:section_end] if section_end > 0 else rest

    documented: set[str] = set()
    for match in BULLET_ROUTE_RE.finditer(section):
        documented.add(route_key(match.group("method"), match.group("path")))
    return documented


def collect_guide_routes(guide_path: Path | None = None) -> set[str]:
    guide_path = guide_path or GUIDE
    text = guide_path.read_text(encoding="utf-8")

    documented: set[str] = set()

    for match in HEADING_ROUTE_RE.finditer(text):
        documented.add(route_key(match.group("method"), match.group("path")))

    documented |= extract_locale_skeleton_bullets(text)

    health_idx = text.find("## Health endpoints")
    if health_idx >= 0:
        health_section = text[health_idx : health_idx + 4000]
        for match in HEALTH_TABLE_RE.finditer(health_section):
            documented.add(route_key(match.group("method"), match.group("path")))

    return documented


def verify(
    host_dir: Path | None = None,
    program: Path | None = None,
    guide_path: Path | None = None,
) -> int:
    host_routes = collect_host_routes(host_dir, program)
    guide_routes = collect_guide_routes(guide_path)

    missing = sorted(key for key in host_routes if key not in guide_routes)
    orphan = sorted(key for key in guide_routes if key not in host_routes)

    if missing:
        print("Host routes missing a dedicated guide entry:", file=sys.stderr)
        for key in missing:
            print(f"  {key}  ({host_routes[key]})", file=sys.stderr)

    if orphan:
        print("Guide entries with no matching Host route:", file=sys.stderr)
        for key in orphan:
            print(f"  {key}", file=sys.stderr)

    if missing or orphan:
        return 1

    print(f"HTTP contract documentation OK: {len(host_routes)} Host routes checked.")
    return 0


def _path_from_env(name: str) -> Path | None:
    raw = os.environ.get(name)
    return Path(raw) if raw else None


def main() -> int:
    if len(sys.argv) > 1:
        print("Usage: verify-http-contract-docs.py (no arguments)", file=sys.stderr)
        return 2

    guide_path = _path_from_env("HTTP_CONTRACT_GUIDE") or GUIDE
    host_dir = _path_from_env("HTTP_CONTRACT_HOST_DIR") or HOST_ENDPOINTS_DIR
    program_env = _path_from_env("HTTP_CONTRACT_PROGRAM")

    if not guide_path.is_file():
        print(f"ERROR: guide not found: {guide_path}", file=sys.stderr)
        return 1

    if not host_dir.is_dir():
        print(f"ERROR: host endpoints dir not found: {host_dir}", file=sys.stderr)
        return 1

    if program_env is not None:
        program = program_env if program_env.is_file() else None
    elif host_dir.resolve() == HOST_ENDPOINTS_DIR.resolve():
        program = PROGRAM_CS if PROGRAM_CS.is_file() else None
    else:
        program = None

    return verify(host_dir, program, guide_path)


if __name__ == "__main__":
    sys.exit(main())