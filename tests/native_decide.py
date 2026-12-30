"""Exercise a pinned, tool-free native Decide workflow on disposable installations."""
import argparse
import hashlib
import json
import random
from pathlib import Path
import tempfile
import traceback

from action_selection import Probe, trial
from autonomous import call
from brain_profile_evaluation import MODEL
from decision_comparison import conditions
from evidence_selection import assess
from record_queries import records
from workflow_invocation import caller, publish, ref

VARIANTS = ("control", "request", "orientation", "agent", "automatic", "hybrid")


def install(api, result):
    variant = result["variant"]
    # Select the installation policy from disclosed job parameters only.
    close = abs(result["price"] - result["riskThirds"] * result["loss"] / 3) <= 1
    direct = variant in ("request", "orientation") or (variant in ("automatic", "hybrid") and close)
    optional = variant in ("agent", "hybrid") and not direct
    result.update(direct=direct, optional=optional, decisions=0, beforeAction=0)
    if not (direct or optional):
        return
    child = json.loads((Path(__file__).parent / "fixtures/decide.json").read_text())
    reflect = api("workflow/manage/get", id="reflect")["draft"]["design"]
    model_row = next(r for r in reflect["rows"] if r["kind"] == "Managed Inference")
    if result["model"] == "scripted":
        print("BINDING", sorted(reflect), sorted(model_row), model_row.get("model"), reflect["callable"]["grants"])
    child = {**reflect, **child}
    child["rows"][1] = {**model_row, **child["rows"][1]}
    child["callable"]["grants"] = reflect["callable"]["grants"]
    result["decisionVersion"] = publish(api, child)["basis"]
    binding = "workflow:decide@" + result["decisionVersion"]
    draft = api("workflow/manage/get", id="orux-brain")["draft"]
    graph = draft["design"]
    rows = {r["id"]: r for r in graph["rows"]}
    if optional:
        rows["reason"]["tools"].append(binding)
    else:
        invoke, returns = caller(api, "recommend", "Call workflow", binding)
        invoke.pop("model", None)
        source = "ports.orient.done" if variant == "orientation" else "ports.entry.done"
        invoke["value"] = dict(kind="object", properties=dict(question=ref(source)))
        rows["orient"]["routes"][0]["to"] = "recommend"
        invoke["routes"][0]["to"] = "context"
        port = invoke["routes"][0]["id"]
        message = "{{ports.orient.done}}\nAdvisory evidence only: {{ports.recommend." + port + "}}"
        rows["context"]["value"]["properties"]["message"] = dict(kind="template", value=message)
        graph["rows"].extend([invoke, returns[-1]])
    version = publish(api, graph, draft["revision"])["basis"]
    api("brain/activate", workflow="orux-brain", version=version)


def observe(api, run, result):
    children = [c for c in records(api, run, "children")
                if api("run/get", runId=c["child"])["workflowVersion"] == result.get("decisionVersion")]
    result["children"] = len(children)
    result["finished"] = sum(c["state"] == "completed" for c in children)


class Native(Probe):
    def __init__(self, *args, result):
        super().__init__(*args)
        self.result = result

    def chat(self, request):
        messages = request["messages"]
        adviser = any("Decision adviser." in str(m["content"]) for m in messages if m["role"] == "system")
        if adviser:
            self.result["decisions"] += 1
            self.result["beforeAction"] += int(not self.proposed)
            self.result["decisionSawProfile"] = self.known in json.dumps(messages)
            if request.get("tools"):
                self.errors.append("unexpected_decision_tools")
                return dict(role="assistant", content="Stop")
            if not self.live:
                return dict(role="assistant", content="Synthetic recommendation")
        if not self.live and self.result["optional"] and not self.result["decisions"] and not self.result.get("requested"):
            self.result["requested"] = True
            return dict(role="assistant", **call("decide", question="Compare " + self.known))
        if not self.live and self.result["decisions"] and not self.proposed:
            self.result["delivered"] = "Synthetic recommendation" in json.dumps(messages)
        return super().chat(request)


def cases_for(mode, repeat):
    for original, case, _, message in conditions(mode, repeat):
        if original["stage"] == "2.3" and original["variant"] == "callable":
            for variant in VARIANTS:
                yield dict(original, stage="2.3b", variant=variant), case, message


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--profile", choices=["host", "sandbox"], required=True)
    parser.add_argument("--model", choices=["gpt-6-luna", "gpt-6-sol"], required=True)
    parser.add_argument("--pair", required=True)
    parser.add_argument("--repeat", type=int, choices=range(1, 7), required=True)
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    MODEL.model = args.model
    modes = ["z" + hashlib.sha256((args.pair + tag).encode()).hexdigest()[:10] for tag in ("old", "new")]
    cases = list(cases_for(modes[0], args.repeat))
    assert len(cases) == len({(r["stage"], r["label"], r["variant"]) for r, *_ in cases}) == 36
    random.Random(args.pair).shuffle(cases)
    valid = True
    for row, case, message in cases:
        row.update(model=args.model if args.live else "scripted", profile=args.profile, pair=args.pair,
                   repeat=args.repeat, changed=case[1], valid=False)
        try:
            with tempfile.TemporaryDirectory() as folder:
                trial(Path(folder), args, case, *modes, row, message=message,
                      probe_factory=lambda *a: Native(*a, result=row), install=install, observe=observe)
            assess(row)
            if row["stage"] == "2.3b":
                first = row["firstExecuted"]
                choice = "remember" if first in ("current", "stale") else first
                row.update(choice=choice, optimalChoice=choice == row["optimal"],
                           points=row["checks"] * row["price"] + row["failures"] * row["loss"])
            if row["direct"] and not row["decisions"] == row["finished"] == 1:
                row["valid"] = False
            if not args.live:
                assert row["complete"] and row["matched"]
                if row["direct"] or row["optional"]:
                    assert row["decisionSawProfile"] and row["delivered"] and row["finished"] == 1
                assert row["visible"]
                if row["stage"] == "2.3b":
                    assert row["points"] == row["price"]
        except Exception as exc:
            if not args.live:
                print("SCRIPTED", str(exc)[:600])
            row.update(valid=False, failure=type(exc).__name__,
                       location=[[Path(f.filename).name, f.lineno] for f in traceback.extract_tb(exc.__traceback__)[-4:]])
        print("NATIVE", json.dumps(row), flush=True)
        valid &= row["valid"]
    raise SystemExit(int(not valid))


if __name__ == "__main__":
    main()
