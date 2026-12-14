"""Fixed, isolated entry point inside MXC. Read a single structured request."""

import json
import os
import sys
from pathlib import Path

library = str(Path(__file__).resolve().parent)
sys.path.insert(0, library)
request = json.load(sys.stdin)
runtime = request["snapshot"]
# MXC resolves grants at launch. Check the mounted view before dispatch,
# including a root replaced with a symlink during policy construction.
for location, identity in [
    (runtime["workspace"], request["projectIdentity"]),
    (runtime["home"], request["homeIdentity"]),
    *((path, None) for path in runtime["shared"]),
]:
    if location:
        path = Path(location)
        if path.resolve(strict=True) != path:
            sys.exit("aliased grant")
        if identity:
            info = path.stat()
            if f"{info.st_dev}:{info.st_ino}" != identity:
                sys.exit("storage identity changed")
if request["tool"] == "shell":
    if sys.platform == "win32" and not runtime["home"]:
        runtime["home"] = os.environ["TEMP"]
    env = {
        "HOME": runtime["home"],
        "XERIS_RUNTIME": json.dumps(runtime),
        "PYTHONPATH": library,
        "PYTHONNOUSERSITE": "1",
        "PYTHONSAFEPATH": "1",
        "PYTHONDONTWRITEBYTECODE": "1",
        "PYTHONUTF8": "1",
    }
    command = request["args"]["command"]
    if sys.platform == "win32":
        env.update(
            SystemRoot=os.environ["SystemRoot"],
            USERPROFILE=runtime["home"],
            TEMP=os.environ["TEMP"],
            TMP=os.environ["TEMP"],
            PATH=os.path.dirname(sys.executable)
            + ";"
            + os.environ["SystemRoot"]
            + "\\System32",
        )
        shell = os.path.join(
            env["SystemRoot"], "System32", "WindowsPowerShell", "v1.0", "powershell.exe"
        )
        import subprocess

        sys.exit(
            subprocess.call(
                [
                    shell,
                    "-NoLogo",
                    "-NonInteractive",
                    "-NoProfile",
                    "-Command",
                    command,
                ],
                env=env,
            )
        )
    env.update(PATH="/usr/bin:/bin", LANG="C.UTF-8", TMPDIR="/tmp")
    # Supply the conventional python spelling on Python 3-only distributions.
    os.execve(
        "/usr/bin/bash",
        [
            "bash",
            "--noprofile",
            "--norc",
            "-c",
            'python() { /usr/bin/python3 "$@"; }; export -f python\n' + command,
        ],
        env,
    )
else:
    from xeris.entry import dispatch

    print(json.dumps(dispatch(request["tool"], request["args"])))
