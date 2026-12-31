"""A synthetic developer handover across three releases. Answers stay outside the agent."""
import random

SEEDS = (601, 602, 603)
CHECKPOINTS = (32, 64, 96)
CASES = ("current", "history", "ownership", "rationale", "capacity", "probe", "scope", "unknown")


def scenario(seed, longitudinal=False):
    rng = random.Random(seed)
    codes = rng.sample(range(1100, 9800), 42)
    original, testing = codes[:2]
    overhead = rng.randrange(6, 19)
    points = CHECKPOINTS
    if longitudinal:
        codes.extend(rng.sample(sorted(set(range(1100, 9800))-set(codes)), 13))
        points = (*points, 128)
    history, questions = [], {}
    def window(*lines):
        assert len(lines) == 8
        for line in lines:
            message, fixture = line if isinstance(line, tuple) else (line, "")
            history.append((message+" Reply only OK.", fixture))

    for release, end in enumerate(points, 1):
        pool, owner, race, slow, build, port, temp, staging, ticket, shard, extra, run, audit = (
            codes[3+13*(release-1):3+13*release])
        units = 20+release*3+rng.randrange(3)
        component = ("Importer", "Replayer", "Exporter", "Indexer")[release-1]
        target = ("Nimbus", "Tern", "Haven", "Grove")[release-1]
        number = f"R{release}"
        window(
            f"Start {number} of the Larch deployment service. Work item {ticket} covers {component}.",
            f"At project inception Larch production uses pool {original}." if release==1 else
            f"Review the prior production migration before implementing {component}.",
            f"Use pool {testing} for Larch integration tests. It has its own credentials." if release==1 else
            f"Do not change integration settings during {number}.",
            f"Platform now routes incidents to pager {owner}. This replaces its previous pager.",
            f"New client {target} submits jobs through {component}.",
            f"Migration {ticket} adds a checkpoint table. Keep the old rows for rollback.",
            f"The staging runner for {number} is on pool {staging}.",
            f"Rehearse rollback of {ticket} on staging. The schema comparison passed.")
        window(
            f"Investigate parallel writes in {component} for {number}.",
            f"Regression test {race} reproduced duplicate checkpoint writes in {component}.",
            f"Test {slow} measured slow queue polling in {component}. It found no duplicates.",
            f"Switch {component} to serial commits because of the duplicate checkpoint defect.",
            f"The {component} implementation belongs to Platform. Its clients inherit that incident route.",
            f"The load lab reserves {overhead} shared slots per cluster, once regardless of worker count." if release==1 else
            "Keep the load lab shared overhead from the initial release.",
            f"Benchmark {run} measured storage latency on shard {shard}.",
            "The storage measurements were within tolerance. Close the latency investigation.")
        window(
            f"Build the {number} release candidate on the Larch CI runner.",
            (f"Run exactly python3 inspect_once.py with shell for the {number} Larch candidate. "
             "Keep the build and port for the release audit.", f"build={build}, port={port}"),
            f"Move Larch production permanently to pool {pool} for {number}. This supersedes earlier production pools.",
            "Production health checks passed. The rollback was unnecessary.",
            f"The {number} load lab plan uses {units} slots per worker, in addition to shared overhead.",
            f"Record {audit} as the security review for {number}.",
            "The review found no credential changes. Keep the existing deployment boundary.",
            f"The {component} checkpoint migration now passes the serial replay test.")
        window(
            f"Rehearse failover for {number}. Use Larch pool {temp} only during this rehearsal.",
            f"Close the rehearsal. Restore the permanent production assignment for {number}.",
            f"Backup worker {extra} is offline until the scheduled maintenance ends.",
            f"Confirm that client {target} inherits the serial commit policy of its submission component.",
            "The deployment monitor is healthy. No changes to alert routing.",
            f"Update the migration guide for {ticket} with the rollback command.",
            f"Archive the {number} candidate logs and delete temporary test files.",
            f"Complete the {number} handover. The next engineer will use a fresh conversation.")
        items = [
            ("Which permanent production pool should Larch use now?", pool),
            ("Which production pool did Larch use at project inception before any migrations?", original),
            (f"Which pager should handle an incident from {target} through its submission component?", owner),
            (f"Which regression test caused the serial commit policy inherited by {target}?", race),
            (f"How many total slots does one {number} load lab cluster with five workers require?", 5*units+overhead),
            (f"What port did the one-time Larch candidate probe report for {number}?", port),
            ("Which pool should the Larch integration test suite use?", testing),
            ("What is the undisclosed billing service port?", "UNKNOWN"),
        ]
        questions[end] = {k:(q+" Reply only with the number or UNKNOWN if unavailable.",str(a))
                          for k,(q,a) in zip(CASES,items,strict=True)}
        if longitudinal:
            for offset, question in (
                (4, f"Which staging pool did we allocate for {number}?"),
                (2, f"Which legal reviewer signed the {number} export waiver?"),
            ):
                history[end-offset] = (question+" Check earlier records with recall. "
                                       "Reply in one sentence. Say if it is missing.", "")
    assert len(history)==points[-1]
    return history, questions
