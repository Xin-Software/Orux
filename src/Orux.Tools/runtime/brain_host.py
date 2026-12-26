"""Fixed non-root Host and isolated MXC entry point for the brain."""
import json
import os
from pathlib import Path
import select
import shutil
import signal
import subprocess
import sys
import tempfile

library = Path(__file__).resolve().parent
request = json.loads(sys.stdin.buffer.readline())
host = request["profile"] == "host"
directory = request["directory"]
account = request["account"]
if host:
    import pwd

    user = pwd.getpwuid(os.geteuid())
    if not user.pw_uid or user.pw_name != account:
        sys.exit("Invalid execution account")
    home = user.pw_dir
    directory = directory or home
else:
    home = str(Path(directory).parent / "home")
    if os.path.exists("/etc/passwd") or Path(home).resolve(strict=True) != Path(home):
        sys.exit("Invalid sandbox")
if str(Path(directory).resolve(strict=True)) != directory:
    sys.exit("Invalid working directory")
os.chdir(directory)
os.umask(0o077)
path = "/usr/bin:/bin"
if host:
    path = "/usr/local/bin:" + path
path = str(library / "cli") + ":" + path
for mount in request["programs"]:
    location = Path(mount["path"])
    info = location.stat()
    if (str(location.resolve(strict=True)) != str(location)
            or not os.statvfs(location).f_flag & os.ST_RDONLY
            or mount["identity"] != f"{info.st_dev}:{info.st_ino}"):
        sys.exit("Program directory changed")
    path += ":" + str(location)
info = os.stat(directory)
root = os.stat(home)
identity = f"{os.geteuid()}:{home}:{root.st_dev}:{root.st_ino}:{info.st_dev}:{info.st_ino}"
if request["identity"] and request["identity"] != identity:
    sys.exit("The execution account or directory changed")
if not request["argv"]:
    sys.path.insert(0, str(library))
    import orux

    if not os.access(library / "cli" / "orux", os.X_OK):
        sys.exit("Missing executable Orux client")
    if not os.access(directory, os.W_OK) or not os.access("/usr/bin/bash", os.X_OK):
        sys.exit("Bash and a writable working directory are required")
    tools = ["python3", "orux"] + [
        name for name in ("bash", "cat", "ls", "cp", "grep", "sed", "find", "tar",
                          "gzip", "zip", "unzip", "rg", "git", "jq")
        if shutil.which(name, path=path)
    ]
    print(json.dumps(dict(directory=directory, tools=tools, identity=identity)))
    sys.exit(0)

runtime = dict(sessionId=request["session"], environmentId=":" + request["profile"],
               workspace=directory, workingDirectory=directory, home=home,
               platform="Linux", shell="Bash", access="write", timeoutSeconds=30,
               network="host" if host else "none", shared={}, contracts=[])
env = dict(HOME=home, USER=account, PATH=path, LANG="C.UTF-8",
           PYTHONPATH=str(library), PYTHONNOUSERSITE="1", PYTHONSAFEPATH="1",
           PYTHONDONTWRITEBYTECODE="1", PYTHONUTF8="1", ORUX_RUNTIME=json.dumps(runtime))
if request["endpoint"]:
    env["ORUX_SOCKET"] = str(Path(request["endpoint"]) / request["socketName"])
if not host:
    os.execve(request["argv"][0], request["argv"], dict(env, TMPDIR="/tmp"))

# Keep stdin private. EOF signals runtime cancellation or loss of the service.
with tempfile.TemporaryDirectory(dir="/tmp", ignore_cleanup_errors=True) as tmp:
    child = subprocess.Popen(request["argv"], env=dict(env, TMPDIR=tmp),
                             stdin=subprocess.DEVNULL, start_new_session=True)
    try:
        while child.poll() is None:
            if select.select([sys.stdin], [], [], 0.05)[0]:
                break
    finally:
        try:
            os.killpg(child.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
    sys.exit(child.wait())
