"""Sample quiescent packaged Linux server resources after complete execution trees."""
import json
import os
import subprocess
import sys
import tempfile
import time
from pathlib import Path
from sqlite_metrics import allocation, reader

from context_queue_performance import memory
from record_queries import records
from installed_model import installed_model, provider_config
from workflow_invocation import caller, finish, host, publish, ref, ret, route, row, typed_graph


def provision(binary, root, model=None):
    state = root / "state"
    home = root / "home"
    home.mkdir()
    config = root / "config"
    env = dict(PATH=os.environ["PATH"], HOME=str(root), ORUX_STATE=str(state),
               XDG_CONFIG_HOME=str(config))
    for args in (["setup", "--non-interactive"], ["environment", "register", "checks", home]):
        subprocess.run([binary, "--admin", *args], env=env, check=True, timeout=30)
    with (config / "orux/config.toml").open("a") as file:
        if model:
            file.write(provider_config(model))
        file.write('\n[access]\ngrants=["tool/shell","environment/checks",'
                   '"provider/simulator","workflow/parent","workflow/child"]\n')
    return state, {"XDG_CONFIG_HOME": str(config), "TMPDIR": str(root)}


def workload(api):
    model = dict(row("model", "Managed Inference", "", [route("done", "Done", "ret")]),
                 provider="simulator", model="echo", value=ref("ports.entry.done"))
    child = typed_graph("child", [model, ret("ret", "ports.model.done")], grants=["provider/simulator"])
    binding = "workflow:child@" + publish(api, child)["basis"]
    call, returns = caller(api, "invoke", "Call workflow", binding)
    publish(api, typed_graph("parent", [call, *returns]))
    session = api("session/start")["sessionId"]
    shell = api("workflow/manage/tool-test-session", tool="shell", environmentId="checks")["sessionId"]

    def cycle(index):
        value = f"turn-{index}"
        rid = api("run/submit", workflow="parent", sessionId=session,
                  input={"value": value}, idempotencyKey=value)["runId"]
        assert value in finish(api, rid)["result"]
        child, = records(api, rid, "children")
        usage = api("usage/get", runId=rid)
        assert child["root"] == rid and usage["calls"] == 1 and usage["unsettled"] == 0
        run = api("run/submit", sessionId=shell, input={"value": {"command": "printf ok"}},
                  idempotencyKey=f"shell-{index}")["runId"]
        assert finish(api, run)["result"]["stdout"] == "ok"
        receipt, = records(api, run, "tools")
        assert receipt["settled"] and receipt["process"]["exitCode"] == 0
        return run

    return cycle


def sample(state, pid, cycles):
    proc = Path(f"/proc/{pid}")
    links = []
    for fd in (proc / "fd").iterdir():
        try:
            links.append(os.readlink(fd))
        except FileNotFoundError:
            continue
    children = []
    for path in proc.glob("task/*/children"):
        try:
            children.extend(path.read_text().split())
        except FileNotFoundError:
            continue
    result = dict(cycles=cycles, **memory(pid), children=children, descriptors=len(links),
                  sockets=sum(link.startswith("socket:") for link in links),
                  databaseHandles=sum(link in {str(state / "orux.db"), str(state / "elsa.db")}
                                      for link in links))
    for name in ("orux", "elsa"):
        path = state / (name + ".db")
        with reader(path) as db:
            result[name], result[name + "Wal"] = allocation(db, path)
    with reader(state / "orux.db") as db:
        def scalar(query):
            return db.execute(query).fetchone()[0]

        result.update(
            runs=scalar("select count(*) from runs"),
            unsettled=scalar("select count(*) from attempts where state<>'settled'"),
            pending=scalar("select count(*) from local_calls where done=0"),
            held=scalar("select count(*) from checkouts where holder is not null"),
            processes=scalar("select count(*) from process_results"))
    return result


def check(current, warm):
    n = current["cycles"]
    assert current["runs"] == 3 * n and current["processes"] == n, current
    assert not any(current[k] for k in ("unsettled", "pending", "held", "children")), current
    assert current["VmHWM"] <= 1024 * 1024, current
    for key, allowance in dict(VmRSS=256 * 1024, descriptors=32, sockets=4, databaseHandles=4).items():
        assert current[key] <= warm[key] + allowance, current
    growth = sum(current[key] - warm[key] for key in ("orux", "elsa"))
    assert growth <= 8 * 1024**2 + (n - warm["cycles"]) * 65536, current


def run(binary, seconds, output):
    with installed_model() as model, tempfile.TemporaryDirectory() as tmp, output.open("w", buffering=1) as log:
        state, config = provision(binary, Path(tmp), model)
        options = dict(binary=binary, args=("--admin", "run"), configuration=config)
        with host(state, True, **options) as api:
            cycle = workload(api)
            start = time.monotonic()
            n = 0
            warm = None
            while True:
                for _ in range(5):
                    n += 1
                    try:
                        last = cycle(n)
                    except Exception:
                        print((state / "service.log").read_text()[-3000:])
                        raise
                current = sample(state, api.pid, n)
                current["seconds"] = time.monotonic() - start
                print(json.dumps(current), file=log)
                warm = warm or current
                check(current, warm)
                if n >= 10 and current["seconds"] >= seconds:
                    break
        with host(state, True, **options) as api:
            assert finish(api, last)["result"]["stdout"] == "ok"
            check(sample(state, api.pid, n), warm)
        print(current)


if __name__ == "__main__":
    run(Path(sys.argv[1]).resolve(), int(sys.argv[2]), Path(sys.argv[3]))
