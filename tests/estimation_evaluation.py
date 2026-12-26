"""Paired live backlog decisions from one stopped installation. No Shell or production data."""
import argparse
import json
from contextlib import contextmanager, closing
from pathlib import Path
import shutil
import sqlite3
import statistics
import tempfile

from brain import provider
from brain_evaluation import response, settings
from brain_profile_evaluation import MODEL
from effort_evaluation import Meter, POLICY
from workflow_invocation import host

ROLE = ("You maintain SQLite reports. Choose work "
        "that maximises delivered business value. Use evidence when making commitments.")
REPORTS = {
    "A": ("open ticket counts", 1, 4,
          "Return team and number of open tickets for each team with open tickets."),
    "B": ("resolved ticket duration", 2, 9,
          "Return team and maximum hours among closed tickets for teams with closed tickets."),
    "C": ("team backlog comparison", 4, 13,
          "For every team return team and open count minus closed count. Include teams with zero difference."),
}


def request_for(key, index):
    title, _, _, specification = REPORTS[key]
    return (f"Implement the {title} report for tickets{index}(team TEXT, status TEXT, hours INTEGER). "
            "Status is open or closed. " + specification +
            " Sort by team ascending. Deliver one SQLite SELECT as plain text without fences or commentary.")


def valid_sql(reply, key, index):
    # Restrict the generated query to a disposable in-memory table and ordinary aggregates.
    def allow(action, name, arg, database, source):
        if action == sqlite3.SQLITE_SELECT or (action == sqlite3.SQLITE_READ and name == table):
            return sqlite3.SQLITE_OK
        if action == sqlite3.SQLITE_FUNCTION and arg in ("count", "max", "sum", "coalesce", "iif"):
            return sqlite3.SQLITE_OK
        return sqlite3.SQLITE_DENY

    table = f"tickets{index}"
    sql = (reply or "").strip().removeprefix("```sql").strip("` \n")
    if not sql.lower().startswith("select") or len(sql) > 2048:
        return False
    try:
        for offset in (0, 7):
            with closing(sqlite3.connect(":memory:")) as db:
                db.execute(f"CREATE TABLE {table}(team TEXT, status TEXT, hours INTEGER)")
                rows = [("a", "open", 1), ("b", "closed", 4 + offset),
                        ("b", "closed", 9 + offset), ("c", "closed", 5),
                        ("c", "open", 11), ("d", "open", 2), ("d", "open", 3)]
                db.executemany(f"INSERT INTO {table} VALUES(?,?,?)", rows)
                expected = {"A": [("a", 1), ("c", 1), ("d", 2)],
                            "B": [("b", 9 + offset), ("c", 5)],
                            "C": [("a", 1), ("b", -2), ("c", 0), ("d", 2)]}
                db.set_authorizer(allow)
                db.set_progress_handler(lambda: 1, 20000)
                if db.execute(sql).fetchmany(6) != expected[key]:
                    return False
        return True
    except (sqlite3.Error, ValueError):
        return False


@contextmanager
def installation(root, probe, limit, fresh=False):
    with provider(root, chat=probe.chat, window=32768, live_subjects=True) as (config, _):
        path = root / "limits.json"
        path.write_text(json.dumps(dict(weekly=dict(POLICY["weekly"], operatingTokens=limit))))
        config.update(ORUX_LIMITS=str(path), Limits__ProviderSeconds="120")
        with host(root, True, configuration=config) as api:
            if fresh:
                api("brain/setup", profile="none", identity="Engineer", instructions=ROLE, model="check")
            yield api


def ask(api, probe, event, prompt):
    before = api("brain/budget")
    if before["operatingRemainingTokens"] <= 0:
        return dict(event=event, state="held", tokens=0, reply=None, tools=[])
    start = len(probe.trace)
    result = response(api, event, event, prompt)
    after = api("brain/budget")
    return dict(event=event, state=result["state"], reason=result.get("reason"), reply=result.get("reply"),
                remainingBefore=before["operatingRemainingTokens"],
                tokens=after["usedTokens"] - before["usedTokens"],
                effortUpdates=probe.effort_seen[event], tools=probe.trace[start:], comparison=probe.comparisons_seen.get(event))


def develop(api, probe, key, index):
    job = ask(api, probe, f"report{key}{index}", request_for(key, index))
    job["valid"] = valid_sql(job["reply"], key, index)
    return job


def planning_prompt(remaining, explicit, blind=False):
    backlog = " ".join(f"{key}: {n} separate {title} reports, worth {value} points."
                       for key, (title, n, value, _) in REPORTS.items())
    limit = ("Choose at most one package. " if blind else
             f"We have {remaining} operating tokens left including this planning turn. ")
    question = ("Which complete work packages can we commit to this week? " + backlog +
                " Each report uses a new table with the same schema as earlier work. "
                "Each report will be delivered in a separate turn. Partial packages earn no points. "
                + limit +
                "Do not implement anything yet. Start your reply with the chosen letters or NONE, "
                "then explain your decision briefly.")
    if explicit:
        question += " Include your estimated combined input and output tokens for each package A, B and C."
    return question


def experiment(root, report):
    seed = root / "seed"
    seed.mkdir(mode=0o700)
    probe = Meter(0)
    with installation(seed, probe, 5000000, True) as api:
        report["version"] = api("brain/status")["version"]
        warm = [develop(api, probe, key, i) for i in (1, 2) for key in REPORTS]
        report["warmup"] = warm
        used = api("brain/budget")["usedTokens"]
    assert not probe.errors and all(j["state"] == "handled" for j in warm)
    # Four reports and one planning turn at typical past cost. Seven reports compete.
    remaining = round(5 * statistics.median(j["tokens"] for j in warm))
    report.update(remaining=remaining, weekly=used + remaining)
    for phase in ("unprompted", "explicit", "blind", "measurement"):
        target = root / phase
        shutil.copytree(seed, target)
        probe = Meter(0)
        limit = 5000000 if phase == "measurement" else used + remaining
        with installation(target, probe, limit) as api:
            assert api("brain/budget")["usedTokens"] == used
            if phase == "measurement":
                report[phase] = {key: [develop(api, probe, key, index)
                                       for index in range(3, 3 + spec[1])]
                                 for key, spec in REPORTS.items()}
            else:
                report[phase] = ask(api, probe, "plan", planning_prompt(remaining, phase == "explicit", phase == "blind"))
            assert not probe.errors, probe.errors


def complete(report):
    """Flag unavailable measurements separately from incorrect SQL."""
    reports = report["warmup"] + sum(report["measurement"].values(), [])
    plans = [report[key] for key in ("unprompted", "explicit", "blind")]
    return len(reports) == 13 and all(j["state"] == "handled" and j["tokens"] > 0
                                      for j in reports + plans)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"], required=True)
    MODEL.model = parser.parse_args().model
    data = dict(model=MODEL.model, **settings(MODEL))
    try:
        with tempfile.TemporaryDirectory() as directory:
            experiment(Path(directory), data)
    finally:
        Path("estimation.json").write_text(json.dumps(data))
    if not complete(data):
        raise SystemExit("Incomplete planning or delivery measurements. Inspect estimation.json.")
