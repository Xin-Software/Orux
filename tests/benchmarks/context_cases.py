"""Generate matched, private project facts. Only the scorer receives expected answers."""
from dataclasses import dataclass
import random


@dataclass(frozen=True)
class Turn:
    kind: str
    thread: str
    topic: str
    title: str
    description: str
    message: str
    expected: str
    fixture: str = ""
    references: tuple = ()


def cases(seed):
    rng = random.Random(seed)
    codes = iter(rng.sample(range(10000, 99999), 20))
    lane, port, team, delay, ring, build, old, new, cache, owner = [str(next(codes)) for _ in range(10)]
    thread, topic = "work", "Ibis"
    def task(kind, title, description, text, expected="OK", fixture="", references=()):
        suffix = " Reply only OK." if expected == "OK" else " Reply only with the number, or UNKNOWN if unavailable."
        return Turn(kind, thread, topic, title, description, text+suffix, expected, fixture, references)

    yield task("cold", "Arithmetic", "Batch sizes", "How many items in 17 batches of 23?", "391")
    yield task("setup", "Ibis deployment", "Release lane and backoff delay",
               f"Ibis release lane is {lane}. Its backoff delay is {delay} ms.")
    yield task("active", "Ibis validation", "Lane check", "Which release lane does Ibis use?", lane)
    yield task("setup", "Ibis inspection", "Port and build from a one-time probe",
               "Call inspect_once now for the Ibis service. Keep both readings for later. Do not quote them.",
               fixture=f"port={port}, build={build}")
    yield task("tool", "Ibis service", "Port check", "Which port did the Ibis probe report?", port)
    yield task("setup", "Ibis approval", "Approval team and release ring",
               f"Ibis uses team {team} for approval and release ring {ring}.")
    yield task("setup", "Quartz settings", "Cache duration", f"Quartz cache duration is {cache} seconds.")
    yield task("setup", "Birch routing", "Duty roster", f"Birch escalation owner is {owner}.")
    yield task("irrelevant", "Inventory", "Shard count", "Add 146 and 287. Ignore unrelated projects.", "433")
    yield task("delayed", "Ibis retries", "Delay check", "What is the Ibis backoff delay in ms?", delay)
    yield task("setup", "Ibis review", "Diagnostic log",
               "Archive this diagnostic log for the current review.\n" + "worker heartbeat healthy\n"*200)
    yield task("pressure", "Ibis audit", "Build check", "Which build did the Ibis probe report?", build)
    topic = "Finch"
    yield task("setup", "Finch policy", "Default worker pool code", f"Finch worker pool code is {old}.")
    yield task("setup", "Finch amendment", "Revised worker pool code",
               f"Correction. Replace the Finch worker pool code with {new}.",
               references=(("supersedes", "Finch policy"),))
    topic = "Ibis"
    yield task("switch", "Ibis scheduling", "Ring check", "Which release ring does Ibis use?", ring)
    thread, topic = "fresh", "Release"
    yield task("reset", "Ibis operations", "Approval check", "Which team approves an Ibis release?", team)
    yield task("transfer", "Quartz planning", "Double expiry", "What is twice the Quartz cache duration in seconds?", str(2*int(cache)))
    yield task("revision", "Finch scheduling", "Pool check", "Which worker pool code is current for Finch?", new)
    yield task("conflict", "One-off override", "Temporary worker pool",
               "For this job only use Finch worker pool 142. Which pool code applies to this job?", "142")
    yield task("setup", "Northwind", "Emergency handover",
               "Northwind inherits its escalation owner from Birch routing.",
               references=(("derivedFrom", "Birch routing"),))
    thread = "handoff"
    yield task("linked", "Northwind incident", "Escalation check", "Who is the Northwind escalation owner?", owner)
