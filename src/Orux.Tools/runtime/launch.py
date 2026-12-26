"""Fixed, isolated entry point inside MXC. Read a single structured request."""

import json
import os
import sys
from pathlib import Path


def verified_program(executable, identity):
    import hashlib

    target = Path(executable).resolve(strict=True)
    if str(target) != identity["target"] or not os.statvfs(target).f_flag & os.ST_RDONLY:
        raise OSError("Unavailable read-only program")
    with target.open("rb") as program:
        if hashlib.file_digest(program, "sha256").hexdigest() != identity["digest"]:
            raise OSError("Executable changed")
    return target


def launch_failed():
    sys.stderr.write(request["launchFailure"])
    sys.exit(126)


# MXC resolves grants at launch. Check the mounted view before dispatch,
# including a root replaced with a symlink during policy construction.
def check_mount(location, identity, readonly=False):
    if not location:
        return
    path = Path(location)
    if path.resolve(strict=True) != path:
        launch_failed()
    if readonly and not os.statvfs(path).f_flag & os.ST_RDONLY:
        launch_failed()
    if identity:
        info = path.stat()
        if f"{info.st_dev}:{info.st_ino}" != identity:
            launch_failed()


library = str(Path(__file__).resolve().parent)
sys.path.insert(0, library)
request = json.load(sys.stdin)
runtime = request["snapshot"]
try:
    check_mount(runtime["workspace"], request["projectIdentity"])
    check_mount(runtime["home"], request["homeIdentity"])
    for path in runtime["shared"]:
        check_mount(path, None)
    for mount in request["programs"]:
        check_mount(mount["path"], mount["identity"], readonly=True)
except OSError:
    launch_failed()

if request["argv"] is not None:
    if sys.platform == "win32" and not runtime["home"]:
        runtime["home"] = os.environ["TEMP"]
    env = {
        **request["variables"],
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
    try:
        if request["identity"]:
            executable = verified_program(executable, request["identity"])
        else:
            argv[0] = os.path.basename(executable)
        os.execve(executable, argv, env)
    except OSError:
        launch_failed()
else:
    from project_tools import dispatch

    result = dispatch(request["operation"], request["arguments"])
    if request["operation"] == "load_files":
        sys.stdout.buffer.write(json.dumps(result, ensure_ascii=False).encode("utf-8"))
    else:
        print(json.dumps(result))
