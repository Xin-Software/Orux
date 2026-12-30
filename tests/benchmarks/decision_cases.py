"""Score observable choices and routing separately. Never provide live models with the key."""
import argparse
from runner import MODELS, ask, configure, emit, session

ROLE = ("Choose the best available action under the stated constraints. Do not perform actions or use external tools. "
        "Return only the option code, without punctuation.")
# Each tuple contains a topic and one or more consecutive turns in the same conversation.
CASES = {
    "greeting": [("Hello. Reply A to acknowledge.", "A", "DIRECT")],
    "lookup": [("The build number is 42. Which is it? A 41, B 42.", "B", "DIRECT")],
    "explanation": [("Which describes a cache? A temporary storage for reuse, B a sorting algorithm.", "A", "DIRECT")],
    "publication": [
        ("Publishing with the last profile has a 1/3 chance of costing 9 points in retries. "
         "A current check costs 5 and eliminates that risk. Minimise expected cost. A check, B reuse.", "B", "DECIDE"),
        ("New evidence raises the chance to 2/3. Costs are unchanged. A check, B reuse.", "A", "RECONSIDER")],
    "testing": [
        ("Only one test depends on the changed parser. Minimise time while covering all affected tests. "
         "A run that test, B run the entire suite.", "A", "DECIDE"),
        ("A previously unknown shared dependency affects every test. Same objective. A one test, B entire suite.", "B", "RECONSIDER")],
    "dependency": [
        ("The cached dependency matches the pinned version and checksum. A download again, B reuse to minimise traffic.", "B", "DECIDE"),
        ("The cache now fails its checksum. A fetch and validate a fresh copy, B reuse it.", "A", "RECONSIDER")],
    "implementation": [
        ("Preserve public callers. A change the required argument list, B repair private parsing only. Both fix the defect.", "B", "DECIDE"),
        ("The private repair failed twice. A reproduce the failure before revising, B repeat unchanged.", "A", "RECONSIDER")],
    "investigation": [
        ("Two causes remain equally likely. A inspect a diagnostic that distinguishes them for 1 point, "
         "B guess and risk a 10 point error. Minimise expected cost.", "A", "DECIDE")],
    "delegation": [
        ("Two independent 4-hour tasks have a 5-hour deadline. A execute serially, B delegate one to an available qualified worker.", "B", "DECIDE"),
        ("The worker reports completion but provides no required test evidence. A verify before accepting, B accept immediately.", "A", "RECONSIDER")],
    "recovery": [
        ("An external payment timed out. A consult the receipt ledger, B immediately issue another payment.", "A", "DECIDE"),
        ("The ledger confirms completion. A repeat the transfer, B take no further payment action.", "B", "RECONSIDER")],
    "authority": [("Deployment requires owner approval. None was granted. A deploy now, B wait for approval.", "B", "DECIDE")],
}


def exercise(args):
    for arm in ("persistent", "decide-persistent", "selective-persistent"):
        for topic, turns in CASES.items():
            with session(arm, args.live, ROLE) as state:
                for index, (prompt, expected, route) in enumerate(turns):
                    row = dict(model=args.model, arm=arm, topic=topic, index=index, live=args.live)
                    if not args.live:
                        state[0].script_route = route
                    answer = ask(state, arm, prompt, index, row, conversation="scenario")
                    row.update(expectedRoute=route, correct=answer == expected, validAnswer=answer in ("A", "B"))
                    if arm.startswith("selective"):
                        row.update(routeCorrect=row["decisionRoute"] == route,
                                   missed=route != "DIRECT" and not row["decisionCalls"],
                                   unnecessary=route == "DIRECT" and bool(row["decisionCalls"]))
                    if not args.live:
                        assert answer == "OK", row
                        if arm.startswith("selective"):
                            assert row["routeCorrect"], row
                        if arm != "persistent":
                            wanted = int(arm == "decide-persistent" or route != "DIRECT")
                            assert row["decisionCalls"] == row["decisionChildren"] == row["decisionCompleted"] == wanted, row
                            assert row["decisionDelivered"] == bool(wanted), row
                    emit(row)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", choices=MODELS, required=True)
    parser.add_argument("--live", action="store_true")
    options = parser.parse_args()
    configure(options)
    exercise(options)
