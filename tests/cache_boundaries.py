"""Check production Chat Completions rendering with local, synthetic responses."""
import json
from pathlib import Path
import tempfile

from brain import provider, wait
from callable_brain import call
from workflow_invocation import host


def inspect(request):
    messages = request["messages"]
    marks = []
    for index, message in enumerate(messages):
        if isinstance(message.get("content"), list):
            part, = message["content"]
            assert part["type"] == "text"
            if "prompt_cache_breakpoint" in part:
                assert part["prompt_cache_breakpoint"] == {"mode": "explicit"}
                marks.append(index)
            message["content"] = part["text"]
    return marks


def exercise(root, model, enabled):
    requests = []

    def chat(request):
        marks = inspect(request)
        requests.append((request, marks))
        if request["messages"][-1]["role"] == "tool":
            return dict(role="assistant", content="Checked")
        return call("progress")

    with provider(root, chat=chat, window=32768) as (config, _):
        path = Path(config["ORUX_MODEL_PROFILES"])
        profile, = json.loads(path.read_text())
        profile.update(Model=model, CacheBreakpoints=enabled, ContextTokens=32768)
        path.write_text(json.dumps([profile]))
        with host(root, True, configuration=config) as api:
            api("brain/setup", model="check", identity="Developer", instructions="Check progress.")
            api("brain/send", conversationId="team", eventId="test", text="Check work.")
            assert wait(api, "team", "test")["reply"] == "Checked"
    (first, start), (last, end) = requests
    assert first["messages"] == last["messages"][:len(first["messages"])]
    assert [m["role"] for m in last["messages"][-2:]] == ["assistant", "tool"]
    assert first["tools"] == last["tools"]
    assert first["messages"][-1]["role"] == "user"
    assert json.loads(first["messages"][-1]["content"])["message"] == "Check work."
    if enabled and model != "check":
        assert start == [len(first["messages"]) - 2], start
        assert end == start + [len(first["messages"]) - 1], end
    else:
        assert start == end == []
    return first["tools"], first["messages"][:-1]


if __name__ == "__main__":
    for name in ("check", "gpt-6-luna", "gpt-6-sol"):
        results = []
        for policy in (False, True):
            with tempfile.TemporaryDirectory() as folder:
                results.append(exercise(Path(folder), name, policy))
        assert results[0] == results[1]
