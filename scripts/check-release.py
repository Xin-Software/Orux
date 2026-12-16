"""Check a requested release against the source version and git ls-remote --tags --refs."""

import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

version = ET.parse("Directory.Build.props").findtext("./PropertyGroup/Version", "")
stable = re.compile(r"(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*)){2}")
if not stable.fullmatch(version) or sys.argv[1:] != [version]:
    raise SystemExit(f"Expected the numeric release version from Directory.Build.props ({version}).")

notes = Path(f"docs/releases/v{version}.md")
if not notes.is_file() or not notes.read_text().strip():
    raise SystemExit(f"Add release notes in {notes}.")


def numbers(value):
    return tuple(map(int, value.split(".")))


for line in sys.stdin:
    ref = line.split()[-1]
    if not ref.startswith("refs/tags/v"):
        continue
    tag = ref.removeprefix("refs/tags/")
    if stable.fullmatch(tag[1:]) and numbers(tag[1:]) >= numbers(version):
        raise SystemExit(f"Release v{version} must be newer than existing tag {tag}.")
