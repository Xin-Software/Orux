"""Offline registration only. Reject existing links to external inodes, special files and nested mounts."""

import json
import os
import re
import stat
import sys
from pathlib import Path


def check(path):
    if sys.platform == "linux":
        for line in Path("/proc/self/mountinfo").read_text().splitlines():
            fields = line.split()
            mount = Path(
                re.sub(r"\\([0-7]{3})", lambda m: chr(int(m[1], 8)), fields[4])
            )
            if path in mount.parents:
                raise ValueError("nested_mount")
            if (
                mount in (path, *path.parents)
                and fields[3] != "/"
                and " - btrfs " not in line
            ):
                raise ValueError("bind_mount_unsupported")
    root = path.stat()
    pending = [path]
    while pending:
        with os.scandir(pending.pop()) as children:
            for entry in children:
                item = entry.stat(follow_symlinks=False)
                if (
                    item.st_dev != root.st_dev
                    or getattr(item, "st_file_attributes", 0)
                    & stat.FILE_ATTRIBUTE_REPARSE_POINT
                ):
                    raise ValueError("nested_mount_or_reparse_point")
                if stat.S_ISDIR(item.st_mode):
                    pending.append(entry.path)
                elif stat.S_ISLNK(item.st_mode):
                    # Linux resolves links in the process mount namespace.
                    continue
                elif not stat.S_ISREG(item.st_mode) or item.st_nlink != 1:
                    raise ValueError("unsafe_file_type_or_hardlink")
    return f"{root.st_dev}:{root.st_ino}"


if __name__ == "__main__":
    try:
        print(json.dumps({"identity": check(Path(sys.argv[1]))}))
    except (OSError, ValueError) as error:
        print(json.dumps({"error": str(error)}))
