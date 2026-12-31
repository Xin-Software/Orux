"""Check native experience authorization, hierarchy and receipt delivery through real workflows."""
import json
from pathlib import Path
import tempfile
import sqlite3

from brain import provider, wait
from callable_brain import call
from workflow_invocation import host, state_directory


def check(root):
    seen, results, requests = {}, {}, {}

    def chat(request):
        messages = request["messages"]
        turn = json.loads(next(m["content"] for m in messages if m["role"]=="user"))
        event = turn["eventId"]
        seen[event] = turn
        if messages[-1]["role"]=="tool":
            if event in requests:
                print(event, messages[-1]["content"][:180])
                results[event] = json.loads(json.loads(messages[-1]["content"])["value"])
        elif event=="skip":
            return call("attend", contextId="exclude", objective="Private", retain=False)
        elif event in requests:
            return call("recall",**requests[event])
        return dict(role="assistant",content="OK")

    def send(event,text="Check",thread="first"):
        api("brain/send",conversationId=thread,eventId=event,text=text)
        try:
            return wait(api,thread,event)
        except AssertionError:
            receipt = next(r for r in api("brain/history",conversationId=thread) if r["eventId"]==event)
            with sqlite3.connect(state_directory(root)/"orux.db") as db:
                db.row_factory=sqlite3.Row
                for row in db.execute("select * from runs where state='failed' limit 5"):
                    print({k:str(v)[:200] for k,v in dict(row).items()})
            print((root/"service.log").read_text()[-1500:] if (root/"service.log").exists() else "no log")
            run = api("run/get",runId=receipt["runId"])
            print(str(run)[-1200:])
            raise

    with provider(root,chat=chat,window=32768) as (config,_):
        config["ORUX_EXPERIMENT_EXPERIENCE_BYTES"]="512"
        with host(root,True,configuration=config) as api:
            api("brain/setup",identity="Tester",instructions="Help.",model="check")
            send("a","Inspect aurora42")
            send("b")
            key = seen["b"]["experience"]["recent"][0]["id"]
            send("skip","Private hidden88")
            for i in range(10):
                send(f"turn{i}", "Z"*90)
            card = seen["turn9"]["experience"]["compacted"]
            requests["page"] = dict(query=card["id"])
            send("page")
            assert len(results["page"]["experience"]["children"])==2
            requests["direct"] = dict(query=key)
            receipt = send("direct",thread="other")
            assert results["direct"]["experience"]["eventId"]=="a"
            assert "a" in [r.get("eventId") for r in receipt["sources"]]
            requests["skipCheck"] = dict(query="hidden88")
            send("skipCheck",thread="other")
            assert "hidden88" not in str(results["skipCheck"].get("experience"))
            requests["notes"] = dict(query=key,evidenceOrder="note")
            send("notes")
            assert "experience" not in results["notes"]
            api("brain/focus",conversationId="first",contextId="private",objective="Inspect")
            requests["route"] = dict(query=key)
            send("route")
            assert "experience" not in seen["route"] and "experience" not in results["route"]


if __name__=="__main__":
    with tempfile.TemporaryDirectory() as directory:
        check(Path(directory))
