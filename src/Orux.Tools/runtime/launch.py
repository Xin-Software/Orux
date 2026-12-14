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
if request["argv"] is not None:
    if sys.platform == "win32" and not runtime["home"]:
        runtime["home"] = os.environ["TEMP"]
    env = {
        "HOME": runtime["home"],
        "ORUX_RUNTIME": json.dumps(runtime),
        "PYTHONPATH": library,
        "PYTHONNOUSERSITE": "1",
        "PYTHONSAFEPATH": "1",
        "PYTHONDONTWRITEBYTECODE": "1",
        "PYTHONUTF8": "1",
    }
    argv = request["argv"]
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
        import subprocess

        sys.exit(subprocess.call(argv, env=env))
    env.update(PATH="/usr/bin:/bin", LANG="C.UTF-8", TMPDIR="/tmp")
    executable = argv[0]
    argv[0] = os.path.basename(executable)
    os.execve(executable, argv, env)
else:
    from project_tools import dispatch

    print(json.dumps(dispatch(request["operation"], request["arguments"])))
