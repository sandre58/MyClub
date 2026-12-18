#!/usr/bin/env python3
"""Reports test durations from TRX files as GitHub notice annotations.

The test session has a 10-minute budget (.runsettings TestSessionTimeout): one notice per
assembly gives its wall-clock time, and one notice lists the slowest test methods
(theory rows summed), so a suite drifting toward the budget shows up before it fails.

Seed profiles (seed-profile-*.txt, written by the Development.Tests Postgres fixtures) found under
the optional second directory are printed as one notice each.

Usage: report-slow-tests.py <directory containing .trx files> [directory with seed profiles]
"""

import pathlib
import re
import sys
import xml.etree.ElementTree as ET
from collections import defaultdict
from datetime import datetime

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def seconds(duration: str) -> float:
    hours, minutes, rest = duration.split(":")
    return int(hours) * 3600 + int(minutes) * 60 + float(rest)


def timestamp(value: str) -> datetime:
    # TRX uses 7 fractional digits; fromisoformat accepts at most 6.
    return datetime.fromisoformat(re.sub(r"(\.\d{6})\d+", r"\1", value))


def escape(text: str) -> str:
    return text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def main() -> int:
    root = pathlib.Path(sys.argv[1])
    top = 25
    methods: dict[str, float] = defaultdict(float)
    for trx in sorted(root.rglob("*.trx")):
        run = ET.parse(trx).getroot()
        storage = run.find("t:TestDefinitions/t:UnitTest", NS)
        assembly = pathlib.Path(storage.get("storage")).stem if storage is not None else trx.stem
        times = run.find("t:Times", NS)
        wall = (timestamp(times.get("finish")) - timestamp(times.get("start"))).total_seconds()
        results = run.findall("t:Results/t:UnitTestResult", NS)
        print(f"::notice title=Test time {escape(assembly)}::{wall:.0f} s wall-clock, {len(results)} results")
        for result in results:
            if result.get("duration"):
                name = result.get("testName").split("(")[0]
                methods[f"{assembly}: {name}"] += seconds(result.get("duration"))

    slowest = sorted(methods.items(), key=lambda item: item[1], reverse=True)[:top]
    if slowest:
        lines = "\n".join(f"{value:7.1f} s  {name}" for name, value in slowest)
        print(f"::notice title=Slowest test methods (theory rows summed)::{escape(lines)}")
    if len(sys.argv) > 2:
        for profile in sorted(pathlib.Path(sys.argv[2]).rglob("seed-profile-*.txt")):
            print(f"::notice title=Seed profile {escape(profile.stem)}::{escape(profile.read_text(encoding='utf-8'))}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
