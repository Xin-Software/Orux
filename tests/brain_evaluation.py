import json
import os
import time
from http.client import HTTPConnection, HTTPSConnection


def response(api, thread, event, message):
    api("brain/send", conversationId=thread, eventId=event, text=message)
    for _ in range(720):
        receipt, = api("brain/history", conversationId=thread, eventId=event)
        if receipt["state"] not in ("running", "queued"):
            return receipt
        time.sleep(.5)
    raise TimeoutError(event)


def settings(args):
    limit = "max_completion_tokens" if args.openai else "max_tokens"
    if args.effort == "low":
        return {"reasoning_effort": "low", limit: 768}
    return {"temperature": 0, "reasoning_effort": "none", limit: 256}


def live(args, messages, usage=None):
    data = json.dumps(dict(model=args.model, messages=messages, **settings(args))).encode()
    headers = {"Content-Type": "application/json"}
    if args.openai:
        connection = HTTPSConnection("api.openai.com", timeout=115)
        headers["Authorization"] = "Bearer " + os.environ["ORUX_TESTING_OPENAI_KEY"]
    else:
        connection = HTTPConnection("127.0.0.1", args.port, timeout=115)
    try:
        connection.request("POST", "/v1/chat/completions", data, headers)
        with connection.getresponse() as stream:
            if stream.status != 200:
                raise RuntimeError(f"Model returned HTTP {stream.status}")
            reply = json.load(stream)
            if usage is not None:
                usage.append(reply.get("usage", {}))
            return reply["choices"][0]["message"]["content"] or ""
    finally:
        connection.close()
