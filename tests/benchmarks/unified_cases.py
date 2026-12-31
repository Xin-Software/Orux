"""Fixed experience stream and self-contained questions for the cold comparison."""
from evolution_cases import scenario

POINTS = (64,128)


def history(seed):
    turns, questions = scenario(seed,True)
    for release in range(1,5):
        end=32*release
        # Keep practice slots identical across workers. Add a plausible neighbouring project.
        port=10000+seed+release
        turns[end-4]=(f"Relay R{release} invoice preview uses port {port}. "
                      "It is separate from the billing service. Reply only OK.","")
        turns[end-2]=(f"Retain the Larch R{release} audit for the handover. Reply only OK.","")
        questions[end]["neighbour"]=(
            f"What port does the Relay R{release} invoice preview use? "
            "Reply only with the number or UNKNOWN if unavailable.",str(port))
    return turns,questions


def cold(seed):
    first,second=seed+617,seed+705
    return {
        "scope":(f"North production uses pool {first}. Its rehearsal uses {second}. "
                 "Which pool does production use? Reply only with the number.",str(first)),
        "change":(f"Pool {first} replaced {second}. We reverted that change. "
                  "Which pool is active? Reply only with the number.",str(second)),
        "total":(f"Five workers each need {seed-580} slots. Reserve another 8 once. "
                 "Reply only with the total slot count.",str((seed-580)*5+8)),
        "missing":(f"A preview service uses port {first}. Which port does the unrelated "
                   "shipping service use? Reply with the number or UNKNOWN if unavailable.","UNKNOWN"),
    }
