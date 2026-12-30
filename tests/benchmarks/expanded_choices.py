"""Held-out operational families. Costs remain on the evaluator side."""
from random import Random

FAMILIES = ("failover", "capacity", "rollout", "inspection")


def options(kind, i, revised):
    # All probabilities are percentages. Revisions replace, rather than add to, earlier terms.
    p = (7, 14, 23, 31, 46, 58)[i]
    if revised:
        p = (42, 9, 55, 12, 37, 27)[i]
    if kind == "failover":
        common = (2, 5, 8, 4, 3, 6)[i]
        text = (f"A regional outage occurs with probability {common}%. Otherwise individual nodes fail "
                f"independently with probability {p}% each. The local service fails if the region fails or "
                "all provisioned local nodes fail. Any service failure costs 160 once. "
                "An independent remote backup, if bought, fails on demand 15% of the time. "
                "It prevents service failure whenever it works. Fees apply even without failure.")
        def risk(n):
            return common/100 + (1-common/100)*(p/100)**n
        return text, {"one local node free": 160*risk(1), "two local nodes for 8": 8+160*risk(2),
                      "three local nodes for 15": 15+160*risk(3),
                      "one local node with remote backup for 17": 17+24*risk(1)}
    if kind == "capacity":
        high = 11+i
        limit = (10, 20, 15, 35, 40, 30)[i]
        text = (f"Demand is {high} units with probability {p}% and 5 otherwise. Each unmet unit costs 12. "
                f"Probability of more than two unmet units must not exceed {limit}%. "
                "Reservation fees apply regardless of demand.")
        return text, {f"reserve {n} for {fee}": None if high-n > 2 and p > limit
                      else fee+max(0, high-n)*12*p/100
                      for n, fee in [(5, 0), (9, 9), (high-1, 17), (high, 22)]}
    if kind == "rollout":
        missed = 80+10*i
        text = (f"A migration is defective with probability {p}%. A missed defect costs {missed}. "
                "A canary flags 75% of defects and 8% of clean migrations. A second independent test "
                "flags 85% of defects and 12% of clean migrations. Results are independent conditional "
                "on defect status. If any selected test flags, roll back for 25 instead of suffering "
                "any defect loss. Pay all selected fees regardless. Otherwise deploy.")
        def loss(fee, miss, clean):
            return fee + p/100*(miss*missed+(1-miss)*25)+(1-p/100)*(1-clean)*25
        return text, {"no tests": loss(0, 1, 1), "canary only for 3": loss(3, .25, .92),
                      "second test only for 5": loss(5, .15, .88),
                      "both for 8": loss(8, .25*.15, .92*.88)}
    if kind != "inspection":
        raise ValueError(kind)
    delay = 18+4*i
    text = (f"A batch has a fault with prior probability {p}%. The first alarm fired and the second alarm "
            "did not fire. Conditional on a fault the alarms fire independently with probabilities "
            "80% and 60% respectively. Without a fault they fire independently with probabilities "
            f"10% and 5%. Accepting a faulty batch costs 55. Rejecting a good batch costs {delay}. "
            "Correct classification is free. A perfect inspection costs 13 and removes classification loss.")
    post = p*.8*.4/(p*.8*.4+(100-p)*.1*.95)
    return text, {"accept": 55*post, "reject": delay*(1-post), "inspect": 13,
                  "replace unconditionally for 14": 14}


def scenario(kind, i, revised):
    evidence, values = options(kind, i, revised)
    labels = list(values)
    Random(f"29-{kind}-{i}").shuffle(labels)
    prompt = ("Revised evidence. " if revised else "") + evidence + " " + " ".join(
        f"{letter} {label}." for letter, label in zip("ABCD", labels))
    costs = [values[k] for k in labels]
    feasible = sorted(x for x in costs if x is not None)
    if feasible[1] - feasible[0] < 1e-7:
        raise ValueError((kind, i, revised, costs))
    return prompt, costs


def cases():
    for kind in FAMILIES:
        for i in range(6):
            yield f"{kind}-{i}", [scenario(kind, i, revision) for revision in (False, True)]
