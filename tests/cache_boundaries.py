"""Check production Responses rendering against a local endpoint before live trials."""
import json
from pathlib import Path
import tempfile

from brain import provider, wait
from workflow_invocation import host


def inspect(request):
    assert request["store"] is False and not request.get("previous_response_id")
    assert not request.get("conversation")
    marks = []
    for index, message in enumerate(request["input"]):
        parts = message.get("content")
        if isinstance(parts, list):
            for part in parts:
                if "prompt_cache_breakpoint" in part:
                    assert part.pop("prompt_cache_breakpoint") == {"mode": "explicit"}
                    marks.append(index)
    return marks


def answer(request, tool):
    if tool:
        output = dict(type="function_call", id="fc_1", call_id="call_1", name="progress",
                      arguments="{}", status="completed")
    else:
        output = dict(type="message", id="msg_2", role="assistant", status="completed",
                      content=[dict(type="output_text", text="Checked", annotations=[])])
    details = dict(cached_tokens=3, cache_write_tokens=5,
                   cache_write_tokens_details=dict(ttl_30m_tokens=5, ttl_12h_tokens=0))
    return dict(id="resp_1" if tool else "resp_2", object="response", created_at=1,
                model=request["model"], status="completed", output=[dict(type="reasoning", id="rs_1", summary=[]), output],
                usage=dict(input_tokens=20, output_tokens=6, total_tokens=26,
                           input_tokens_details=details, output_tokens_details=dict(reasoning_tokens=1)))


def exercise(root, model, enabled):
    requests = []

    def chat(request):
        assert request["reasoning"]["effort"] == "low"
        assert all(tool["strict"] is False for tool in request["tools"])
        marks = inspect(request)
        requests.append((request, marks))
        return answer(request, len(requests) == 1)

    with provider(root, chat=chat, window=32768) as (config, _):
        path = Path(config["ORUX_MODEL_PROFILES"])
        profile, = json.loads(path.read_text())
        profile.update(Model=model, CacheBreakpoints=enabled, ContextTokens=32768,
                       ReasoningEffort="low", ChatSimulator=False, OutputCap=768)
        path.write_text(json.dumps([profile]))
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Developer", instructions="Check progress.")
            api("brain/send", conversationId="team", eventId="test", text="Check work.")
            record = wait(api, "team", "test")
            assert record["reply"] == "Checked"
            rows = api("execution/models", executionId=record["runId"])["items"]
            assert len(rows) == 2
            for row in rows:
                assert row["cachedTokens"] == 3 and row["ordinaryInputTokens"] == 12, row
                assert row["cacheWrites"] == dict(total=5, short=5, extended=0)
    (first, start), (last, end) = requests
    assert first["input"] == last["input"][:len(first["input"])]
    assert [m["type"] for m in last["input"][-2:]] == ["function_call", "function_call_output"]
    assert all(t["call_id"] == "call_1" for t in last["input"][-2:])
    assert first["tools"] == last["tools"]
    assert first["input"][-1]["role"] == "user"
    assert "Check work." in str(first["input"][-1]["content"])
    if enabled and model != "check":
        assert start == [len(first["input"]) - 2], start
        assert end == start + [len(first["input"]) - 1], end
    else:
        assert start == end == []
    return first["tools"], first["input"][:-1]


if __name__ == "__main__":
    for name in ("check", "gpt-6-luna", "gpt-6-sol"):
        results = []
        for policy in (False, True):
            with tempfile.TemporaryDirectory() as folder:
                results.append(exercise(Path(folder), name, policy))
        assert results[0] == results[1]
