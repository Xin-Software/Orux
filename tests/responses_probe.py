"""Pass the production Responses payload through unchanged. Keep credentials outside the Host."""
from http.client import HTTPSConnection
import json
import os
import time

from openai_session_smoke import history_item


def forward(body):
    connection = HTTPSConnection("api.openai.com", timeout=115)
    try:
        connection.request("POST", "/v1/responses", json.dumps(body).encode(),
                           {"Content-Type": "application/json",
                            "Authorization": "Bearer " + os.environ["ORUX_TESTING_OPENAI_KEY"]})
        with connection.getresponse() as stream:
            result = json.load(stream)
            if stream.status != 200:
                error = result.get("error") or {}
                raise RuntimeError(f'HTTP {stream.status} {error.get("code")} {error.get("param")}')
            return result
    finally:
        connection.close()


def measure(probe, body, breakdown):
    assert body["store"] is False and "previous_response_id" not in body
    assert body["max_output_tokens"] == 768 and body["reasoning"]["effort"] == "low"
    assert "temperature" not in body
    # This view is for the existing evidence scorer only. Never submit it to the model.
    messages = [history_item(item) for item in body["input"]]
    turn = probe.observe(dict(messages=messages, tools=body.get("tools", [])))
    row = probe.rows[-1]
    row["marks"] = sum("prompt_cache_breakpoint" in part for item in body["input"]
                       for part in item.get("content", []) if isinstance(part, dict))
    start = time.monotonic()
    result = forward(body)
    row.update(breakdown(result["usage"]), ms=round((time.monotonic() - start) * 1000),
               transport="responses", model=result["model"])
    kinds = {"function_call", "reasoning", "message"}
    row["items"] = [i["type"] if i["type"] in kinds else "other" for i in result["output"]]
    row["encryptedReasoning"] = any(i["type"] == "reasoning" and i.get("encrypted_content") is not None
                                    for i in result["output"])
    row["completed"] = result.get("status") == "completed"
    print("WIRE", json.dumps({k: row[k] for k in (
        "step", "items", "encryptedReasoning", "completed", "reads", "writes", "input", "output")}), flush=True)
    calls = [dict(function=item) for item in result["output"] if item["type"] == "function_call"]
    row["proposals"] = [c["function"]["name"] for c in calls]
    probe.approve(dict(tool_calls=calls), turn.get("eventId") if isinstance(turn, dict) else None)
    return result


def trace_turn(api, event, record, policy):
    """Flush only selected counters and state codes before the next admission."""
    rows = (api("execution/models", executionId=record["runId"])["items"]
            if record.get("runId") else [])
    details = dict(event=event, policy=policy, state=record["state"],
                   attempts=[{k: row.get(k) for k in (
                       "status", "finishReason", "inputTokens", "outputTokens",
                       "cachedTokens", "cacheWrites", "responseEvidence")} for row in rows])
    print("TURN", json.dumps(details), flush=True)
    return details
