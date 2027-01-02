"""Bound estimated input and check the actual message sequence at each inference."""
import json
from pathlib import Path
import tempfile

from brain import call, provider, send
from immediate_context import batch_history, prefer
from workflow_invocation import host


def exercise(state):
    marker = "Juniper evidence " + "sample " * 90
    actions = iter([call("search_memory", query="Juniper"), call("read_memory", ids=["m1"]),
                    call("read_memory", ids=["m1"]), call("search_memory", query="Xylophone")])

    def chat(request):
        messages = request["messages"]
        last = messages[-1]
        if last["role"] == "tool" or last["content"] == "Inspect":
            answer = next(actions, None)
            if answer:
                answer["tool_calls"][0]["id"] += str(len(messages))
                return answer
        return dict(role="assistant", content="OK")

    with provider(state, chat=chat, window=32768) as (config, requests):
        prefer(config, 20000)
        with host(state, True, configuration=config) as api:
            api("brain/setup", identity="Atlas", instructions="Review work.", model="check")
            send(api, "seed", "source", marker)
            turn = send(api, "inspect", "project", "Inspect")
            follow = send(api, "next", "project", "Continue")

            def estimates(receipt):
                row, = api("brain/resources", runId=receipt["runId"])["items"]
                reports = [a["sections"] for a in row["usage"]["attempts"]]
                return [s["fixedTokens"] + sum(s["after"].values()) for s in reports]

            costs = estimates(turn)
            after, = estimates(follow)
            sizes = [len(json.dumps(m, ensure_ascii=False).encode()) for m in requests[1:]]
            print(json.dumps(dict(estimated=costs, nextTurn=after, messageBytes=sizes)), flush=True)
            assert len(requests) == 7 and len(costs) == 5
            active = requests[1:-1]
            assert [m["content"] for m in active[0] if m["role"] != "system"] == ["Inspect"]
            for previous, current in zip(active, active[1:]):
                assert current[:-2] == previous
                action, result = current[-2:]
                invocation, = action["tool_calls"]
                assert result["role"] == "tool" and invocation["id"] == result["tool_call_id"]
            for i in (2, 3):
                page = json.loads(json.loads(active[i][-1]["content"])["value"])
                document, = page["documents"]
                assert document["id"] == "m1" and marker in document["content"]
            assert not json.loads(json.loads(active[-1][-1]["content"])["value"])["cards"]
            assert [m["content"] for m in requests[-1] if m["role"] != "system"] == ["Inspect", "OK", "Continue"]
            assert marker not in str(requests[-1])
            # Allow modest variation over the measured 1216 + 295 + 525 + 528 + 183.
            assert 0 < costs[0] <= 1350 and 0 < after <= costs[0] + 40
            for a, b, limit in zip(costs[:-1], costs[1:], (340, 600, 600, 220), strict=True):
                assert 0 < b - a <= limit, (a, b, limit)
            assert sizes[-1] <= sizes[0] + 120


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as folder:
        exercise(Path(folder))
    with tempfile.TemporaryDirectory() as folder:
        batch_history(Path(folder), True, True)
