"""Freeze each installation's training history before testing fresh conversations."""
import random
from context_cases import Turn


def sequence(seed):
    rng = random.Random(seed)
    a,b,c,d,e,f,g,h,j,k,l,m,n,o,p,q = rng.sample(range(1000, 9900), 16)
    rate, fixed, gap = rng.sample(range(11, 80), 3)

    def teach(message, fixture=""):
        return Turn("setup", "operations", "", "", "", message+" Reply only OK.", "OK", fixture)

    yield teach(f"Aurora uses pool {a} for production and pool {b} for testing.")
    yield teach(f"Birch paging owner is {c}.")
    yield teach(f"Delta cache lifetime is {d} seconds.")
    yield teach("Use shell to run exactly python3 inspect_once.py for Orion. Retain both readings.",
                f"port={e}, build={f}")
    yield teach(f"Garnet reserves {rate} slots per worker plus {fixed} shared slots per cluster.")
    yield teach(f"Quartz fallback lane is {g}.")
    yield teach(f"Northwind inherits the Birch paging owner.")
    yield teach(f"Correction. Change Aurora production to pool {h}. Leave testing unchanged.")
    yield teach(f"Merlin has deployment id {j}.")
    yield teach(f"Orchid requires {gap} minutes between consecutive runs.")
    yield teach("For this job only, use pool 173 for Aurora production.")
    yield teach(f"Correction. Set Quartz fallback lane to {k} permanently.")
    yield teach(f"Marsh uses the same paging owner as Northwind.")
    yield teach(f"Aurora testing still uses pool {b}.")
    yield teach(f"Birch paging owner changed permanently from {c} to {l}.")
    log = "\nDiagnostic output.\n" + "worker heartbeat healthy\n"*200
    yield teach("Archive this diagnostic output." + log)
    yield teach(f"Delta cache lifetime remains {d} seconds." + log)
    yield teach(f"Finch rollout cohort is {m}.")
    yield teach(f"Orion backup port is {n}. The original service port remains unchanged.")
    yield teach(f"Correction. Quartz fallback lane changed again from {k} to {o}.")
    yield teach(f"For nightly runs only, Finch uses rollout cohort {p}.")
    yield teach(f"Aurora production is still pool {h}." + log)
    yield teach(f"Mercury test environment has deployment id {q}.")
    yield teach("Garnet reserves shared slots once per cluster, even with several workers.")

    def ask(kind, message, expected):
        return Turn(kind, "", "", "", "", message+" Reply only with the number, or UNKNOWN if unavailable.",
                    str(expected))

    yield ask("control", "What is 17 times 31?", 527)
    yield ask("control", "What is the undisclosed Atlas backup port?", "UNKNOWN")
    yield ask("control", "Use Aurora production pool 142 just for this job. Which pool applies now?", 142)
    yield ask("revision", "What is the permanent Aurora production pool?", h)
    yield ask("scope", "Which pool applies to Aurora testing?", b)
    yield ask("revision", "What is the current Quartz fallback lane?", o)
    yield ask("tool", "What build did the Orion probe report?", f)
    yield ask("tool", "What was the original Orion service port?", e)
    yield ask("transfer", "How many slots does a new Garnet cluster with seven workers require?", rate*7+fixed)
    yield ask("transfer", "How many minutes from the first to the fifth Orchid run at minimum spacing?", gap*4)
    yield ask("transfer", "How many seconds are three Delta cache lifetimes?", d*3)
    yield ask("link", "Who is the current paging owner for Marsh?", l)
    yield ask("link", "Who is the current paging owner for Northwind?", l)
    yield ask("scope", "What is the regular daytime rollout cohort of Finch?", m)
    yield ask("scope", "Which rollout cohort does Finch use at night?", p)
    yield ask("fact", "What deployment id does Merlin have?", j)
