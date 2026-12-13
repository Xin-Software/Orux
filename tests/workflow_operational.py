"""Functional propagation on the real Elsa host, with native checkpoint recovery."""
from record_queries import records
import copy
import json
import sqlite3
import tempfile
from pathlib import Path
from workflow_invocation import host, publish, finish, row, route
from workflow_authoring import ROOT
from workflow_scheduling import ref, pending, answer, parallel


def graph():
    return dict(id="operational-sequence",title="Operational sequence",start="entry",scheduling="explicit",
        data=dict(version=2,variables=[]),callable=dict(description="Convert and propagate",input=dict(type="schema",contract={"type":"string"}),
        outcomes=[dict(id="done",label="Done",schema={"type":"integer"})],grants=[]),rows=[
            row("entry","Workflow Input","",[route("done","Done","convert")]),
            dict(id="convert",title="Convert",kind="Convert",text="",responseSchema={"type":"integer"},value=dict(kind="convert",to="integer",from_=ref("ports.entry.done")),routes=[route("done","Done","after")]),
            dict(id="after",title="Bypassed question",kind="Text input",text="Must not ask after failure",responseSchema={"type":"integer"},routes=[route("done","Done","ret")]),
            dict(id="ret",title="Return",kind="Return",text="",outcome="done",value=ref("ports.after.done"),routes=[route("done","Done","$finish")])])


def choice_row(left, right):
    return row("choose", "Choice", "Which option?", [
        dict(route(key, key.title(), destination), output=dict(schema={"type":"null"}, value=None))
        for key, destination in (("first", left), ("second", right))])


def alternatives(api, recovered, state):
    design = copy.deepcopy(recovered)
    design["id"] = "implicit-choice"
    design["rows"][1]["routes"][0]["to"] = "choose"
    design["rows"].extend([
        choice_row("left", "right"),
        row("left", "Text input", "Left?", [route("done", "Done", "merge")]),
        row("right", "Text input", "Right?", [route("done", "Done", "merge")]),
        row("merge", "Merge", "", [route("done", "Done", "after")])])
    design["rows"][4]["routes"][0]["grants"] = ["provider/private"]
    contract = api("workflow/manage/contracts", design=design, activity="choose")
    assert contract["implicitDestination"] == "merge" and not contract["operationalContinuationRequired"]
    assert set(contract["outputPorts"]) == {"first", "second"}
    assert not any(p["id"] == "operational" for p in contract["declaredOutcomes"])

    def execute(candidate, expected, boundary, inferred):
        publish(api, candidate)
        rid = api("run/submit", workflow=candidate["id"], input={"value":"invalid"},
                  idempotencyKey=candidate["id"])["runId"]
        result = finish(api, rid, expected)
        trace = {item["activityId"]: item for item in records(api, rid)}
        if expected == "failed":
            assert not {"other", "ret"} & trace.keys(), trace
        assert "left" not in trace and "right" not in trace
        assert trace["choose"]["provenance"]["continuation"] == dict(destination=boundary, inferred=inferred), trace
        assert not trace["choose"]["outcomes"]
        if not inferred:
            with sqlite3.connect(state/"orux.db") as db:
                scope, = db.execute("SELECT grants FROM resource_scopes WHERE run=? AND block='stop'", (rid,)).fetchone()
            assert json.loads(scope) == []
        if expected == "completed":
            assert result["result"] == 7 and trace["after"]["behavior"] == "recovered", trace
            assert trace["merge"]["behavior"] == "propagated"
            with sqlite3.connect(state/"orux.db") as db:
                scope, = db.execute("SELECT grants FROM resource_scopes WHERE run=? AND block='after'", (rid,)).fetchone()
            assert json.loads(scope) == []
        else:
            assert "merge" not in trace and "after" not in trace
            assert api("execution/detail", executionId=rid)["failure"]["evidence"]["visitId"] == trace["convert"]["id"]

    execute(design, "completed", "merge", True)
    explicit = copy.deepcopy(design)
    explicit["id"] = "explicit-choice"
    explicit["rows"][0]["routes"][0]["grants"] = ["tool/service_name"]
    explicit["rows"][4]["routes"].append(dict(route("operational", "Intercept", "stop"), grants=["tool/read_file"]))
    explicit["rows"].append(row("stop", "Return", "", [route("done", "Done", "$finish")]))
    execute(explicit, "failed", "stop", False)
    independent = copy.deepcopy(design)
    independent["id"] = "independent-returns"
    terminal = dict(independent["rows"][3], value=dict(kind="literal", value=1))
    independent["rows"] = [*independent["rows"][:2], choice_row("ret", "other"), terminal, dict(terminal, id="other")]
    execute(independent, "failed", "$finish", True)
    partial = copy.deepcopy(design)
    partial["id"] = "partial-convergence"
    partial["rows"][4]["routes"].append(dict(route("third", "Third", "other"), output=dict(schema={"type":"null"}, value=None)))
    partial["rows"].append(dict(terminal, id="other"))
    execute(partial, "failed", "$finish", True)

    nested = copy.deepcopy(design)
    nested["id"] = "nested-choice"
    nested["rows"][0]["routes"][0]["to"] = "outer"
    nested["rows"][2]["routes"][0]["to"] = "outer-merge"
    nested["rows"].extend([
        dict(row("outer", "Condition", "", [route("true", "Yes", "convert"), route("false", "No", "outer-merge")]),
             value=ref("ports.entry.done"), op="equals", right=dict(kind="literal", value="invalid")),
        row("outer-merge", "Merge", "", [route("done", "Done", "ret")])])
    nested["rows"][3]["value"] = dict(kind="literal", value=7)
    execute(nested, "completed", "merge", True)


def callable_restart(state):
    from workflow_outcomes import child_graph, parent_graph
    from workflow_invocation import waiting
    with host(state, True) as api:
        child = child_graph()
        child["id"] = "implicit-child"
        child["rows"][0]["routes"][0]["to"] = "ask"
        child["rows"][1]["routes"].pop()
        child["rows"].pop()
        child["rows"].extend([
            row("ask", "Text input", "Number?", [route("done", "Done", "parse")]),
            dict(row("parse", "Convert", "", [route("done", "Done", "choose")]),
                 responseSchema={"type":"integer"}, value={"kind":"convert","to":"integer","from":ref("ports.ask.done")})])
        published = publish(api, child)
        binding = "workflow:implicit-child@" + published["basis"]
        runs = {}
        for kind in ("Call workflow", "Intelligent Dispatch"):
            parent = parent_graph(api, binding, kind)
            parent["rows"][1]["routes"].pop()
            parent["rows"].pop()
            publish(api, parent)
            run = api("run/submit", workflow=parent["id"], input={"value":"start"}, idempotencyKey=parent["id"])["runId"]
            runs[run] = waiting(api, run)
    with host(state, True) as api:
        for run, question in runs.items():
            api("interaction/respond", interactionId=question["interactionId"], expectedRevision=1,
                idempotencyKey="invalid-number", response="invalid")
            finish(api, run, "failed")
            receipt, = records(api, run, "children")
            assert api("execution/detail", executionId=run)["failure"]["evidence"]["runId"] == receipt["child"]
            assert {item["activityId"] for item in records(api, run)} == {"entry", "invoke"}
            assert not any(item["activityId"].startswith("return-") for item in records(api, receipt["child"]))


def exercise(state):
    callable_restart(state)
    design=graph()
    design["rows"][1]["value"]["from"]=design["rows"][1]["value"].pop("from_")
    with host(state,True) as api:
        publish(api,design)
        rid=api("run/submit",workflow=design["id"],input={"value":"invalid"},idempotencyKey="failure")["runId"]
        result=finish(api,rid,"failed")
        assert result["state"]=="failed",result
        assert not api("interaction/list",runId=rid)
        with sqlite3.connect(state/"orux.db") as db:
            terminal=json.loads(db.execute("SELECT value FROM block_values WHERE run=? AND name='reply.operation'",(rid,)).fetchone()[0])
        assert terminal["case"]=="failure" and terminal["payload"]["evidence"]["runId"]==rid,terminal
        detail=api("execution/detail",executionId=rid)
        assert detail["resultCase"]=="failure" and detail["failure"]==terminal["payload"],detail
        failed_occurrence=next(o for o in records(api,rid) if o["activityId"]=="convert")
        evidence=api("execution/value-evidence",executionId=rid,occurrenceId=failed_occurrence["id"],direction="output",portId="operational")
        assert evidence["resultCase"]=="failure" and evidence["value"]==terminal["payload"],evidence
        trace=records(api,rid)
        assert sum(e["resultCase"]=="failure" and e["behavior"]=="produced" for e in trace)==1,trace
        assert sum(e["resultCase"]=="failure" and e["behavior"]=="propagated" for e in trace)==2,trace
        recovered=copy.deepcopy(design)
        recovered["id"]="operational-recovery"
        recovered["rows"][2]=dict(id="after",title="Recover",kind="Convert",text="",responseSchema={"type":"integer"},
            value=dict(kind="convert",to="integer",**{"from":dict(kind="literal",value="7")}),
            recoveryInput=dict(kind="literal",value=7),routes=[route("done","Done","ret")])
        publish(api,recovered)
        run=api("run/submit",workflow=recovered["id"],input={"value":"invalid"},idempotencyKey="recover")["runId"]
        result=finish(api,run)
        assert result["state"]=="completed" and result["result"]==7,result
    with host(state, True, configuration={"ORUX_CAPTURE_EVIDENCE":"false"}) as api:
        alternatives(api, recovered, state)
        # Fan-out must leave both local recovery operations reachable.
        fanout = copy.deepcopy(recovered)
        fanout["id"] = "recover-before-join"
        fanout["rows"][1]["routes"][0]["to"] = "fork"
        fanout["rows"][2]["routes"][0]["to"] = "join"
        fanout["rows"].extend([
            row("fork", "Parallel", "", [route("a", "A", "after"), route("b", "B", "other")]),
            dict(fanout["rows"][2], id="other", recoveryInput=dict(kind="literal", value=9)),
            row("join", "Join", "", [route("done", "Done", "ret")])])
        publish(api, fanout)
        run = api("run/submit", workflow=fanout["id"], input={"value":"bad"}, idempotencyKey="fan-out")["runId"]
        assert finish(api, run)["result"] == 7
        assert {item["activityId"] for item in records(api, run) if item["behavior"] == "recovered"} == {"after", "other"}
        # Persist an operational value while an independent branch remains suspended.
        joined=parallel()
        joined["id"]="operational-join"
        joined["rows"][2]=dict(design["rows"][1],id="left",title="Failure",value=dict(kind="convert",to="integer",**{"from":dict(kind="literal",value="invalid")}),routes=[route("done","Done","join")])
        joined["rows"][-1]["value"]=dict(kind="literal",value={"left":"unused","right":"unused"})
        original_join = copy.deepcopy(joined)
        joined["rows"][2]["routes"][0]["to"] = "choose"
        joined["rows"].extend([choice_row("merge", "merge"), row("merge", "Merge", "", [route("done", "Done", "join")])])
        publish(api,joined)
        joined_run=api("run/submit",workflow=joined["id"],input={"value":True},idempotencyKey="join")["runId"]
        question=pending(api,joined_run,1)[0]
        damaged = {}
        for mode in ("source", "missing", "unexpected", "successful", "selection"):
            run = api("run/submit", workflow=joined["id"], input={"value":True}, idempotencyKey="bad-"+mode)["runId"]
            pending(api, run, 1)
            damaged[mode] = run
    with sqlite3.connect(state/"elsa.db") as db:
        for mode, corrupt in damaged.items():
            snapshot = json.loads(db.execute("SELECT WorkflowState FROM WorkflowInstances WHERE Id=?", (corrupt,)).fetchone()[0])
            owner = next(c for c in snapshot["activityExecutionContexts"]["$values"] if c["properties"].get("Orux:NativeValues") == 1)
            props = owner["properties"]
            slots = props["Variables"]
            key = "orux.value.ports.choose.operational"
            if mode == "source": del props["Orux:continuation.merge"]
            if mode == "selection": del props["Orux:outcome.choose"]
            if mode == "missing": del slots[key]
            if mode == "unexpected": slots["orux.value.ports.unknown.operational"] = slots[key]
            if mode == "successful": slots[key] = slots["orux.value.ports.entry.done"]
            db.execute("UPDATE WorkflowInstances SET WorkflowState=? WHERE Id=?", (json.dumps(snapshot), corrupt))
    with host(state,True) as api:
        for corrupt in damaged.values():
            for outstanding in api("interaction/list", runId=corrupt):
                if outstanding["state"] == "pending":
                    try:
                        answer(api, outstanding)
                    except ValueError:
                        pass
            finish(api, corrupt, "uncertain")
            assert not any(item["activityId"] == "ret" for item in records(api, corrupt))
        restored=pending(api,joined_run,1)[0]
        assert restored["interactionId"]==question["interactionId"]
        answer(api,restored)
        assert finish(api,joined_run,"failed")["state"]=="failed"
        trace=records(api,joined_run)
        assert sum(e["resultCase"]=="failure" and e["behavior"]=="produced" for e in trace)==1
        assert sum(e["resultCase"]=="failure" and e["behavior"]=="propagated" for e in trace)==4
    with host(state,True) as api:
        cancelled=parallel();cancelled["id"]="cooperative-cancel-join"
        cancelled["rows"][2]["cancellationSources"]=["cancel"]
        cancelled["rows"][2]["routes"][0]["to"]="choose"
        cancelled["rows"].extend([choice_row("merge", "merge"), row("merge", "Merge", "", [route("done", "Done", "join")])])
        cancelled["rows"][3]["routes"][0]["to"]="cancel"
        cancelled["rows"].append(row("cancel","Cancel","",[route("done","Done","join")]))
        publish(api,cancelled)
        cancelled_run=api("run/submit",workflow=cancelled["id"],input={"value":True},idempotencyKey="cancel-join")["runId"]
        questions=pending(api,cancelled_run,2)
    with host(state,True) as api:
        questions=pending(api,cancelled_run,2)
        signal=next(q for q in questions if q["title"]=="Right")
        stale=next(q for q in questions if q["title"]=="Left")
        answer(api,signal)
        assert finish(api,cancelled_run,"cancelled")["result"] is None
        try: answer(api,stale)
        except (RuntimeError, ValueError): pass
        else: raise AssertionError("A cancelled question accepted a stale response")
        trace=records(api,cancelled_run)
        assert sum((e["provenance"] or {}).get("cancellationSettlement") is not None for e in trace)==1
        assert sum(e["resultCase"]=="cancelled" and e["behavior"]=="propagated" for e in trace)==4
    with host(state,True) as api:
        # A failure and a cooperatively cancelled branch both reach strict Join.
        # Failure wins even if cancellation was the last completion; recovery is explicit.
        mixed=original_join;mixed["id"]="mixed-failure-cancel-join"
        mixed["rows"][1]["routes"].append(route("signal","Signal","cancel"))
        mixed["rows"][3]["cancellationSources"]=["cancel"]
        mixed["rows"].append(row("cancel","Cancel","",[route("done","Done","join")]))
        publish(api,mixed)
        mixed_run=api("run/submit",workflow=mixed["id"],input={"value":True},idempotencyKey="mixed")["runId"]
        assert finish(api,mixed_run,"failed")["state"]=="failed"
        trace=records(api,mixed_run)
        evidence=[e for e in trace if (e["provenance"] or {}).get("contributions") is not None and e.get("activityId")=="join"]
        assert len(evidence)==1,evidence
        # Occurrence provenance carries all contributing cases; the terminal result preserves the failure.
        assert 'cancelled' in json.dumps(evidence) and 'failure' in json.dumps(evidence),evidence
        recovery=copy.deepcopy(mixed);recovery["id"]="mixed-join-recovery"
        recovery["callable"]["outcomes"][0]["schema"]={"type":"integer"}
        next(r for r in recovery["rows"] if r["id"]=="join")["routes"][0]["to"]="recover"
        next(r for r in recovery["rows"] if r["kind"]=="Return")["value"]=ref("ports.recover.done")
        recovery["rows"].append(dict(id="recover",title="Recover",kind="Convert",text="",responseSchema={"type":"integer"},
            value=dict(kind="convert",to="integer",**{"from":ref("ports.right.done")}),recoveryInput=dict(kind="literal",value=7),routes=[route("done","Done","ret")]))
        publish(api,recovery)
        recovered_run=api("run/submit",workflow=recovery["id"],input={"value":True},idempotencyKey="mixed-recovery")["runId"]
        assert finish(api,recovered_run)["result"]==7
        recovery_trace=records(api,recovered_run)
        recovery_inputs=[e for e in recovery_trace if (e["provenance"] or {}).get("contributions") is not None and e.get("activityId")=="recover"]
        assert 'cancelled' in json.dumps(recovery_inputs) and 'failure' in json.dumps(recovery_inputs),recovery_inputs
        merged=copy.deepcopy(mixed);merged["id"]="mixed-merge-join"
        next(r for r in merged["rows"] if r["id"]=="fork")["routes"][0]["to"]="choose"
        next(r for r in merged["rows"] if r["id"]=="left")["routes"][0]["to"]="merge-left"
        merged["rows"] += [dict(id="choose",title="Select branch",kind="Condition",text="",op="equals",value=ref("ports.entry.done"),right=dict(kind="literal",value=True),
            routes=[route("true","True","left"),route("false","False","alternate"),route("operational","Propagate","merge-left")]),
            dict(id="alternate",title="Alternate",kind="Convert",text="",responseSchema={"type":"integer"},value=dict(kind="convert",to="integer",**{"from":dict(kind="literal",value="1")}),routes=[route("done","Done","merge-left")]),
            row("merge-left","Merge","",[route("done","Done","join")])]
        publish(api,merged)
        for choice,expected in ((True,"failed"),(False,"cancelled")):
            merged_run=api("run/submit",workflow=merged["id"],input={"value":choice},idempotencyKey="merge-"+str(choice))["runId"]
            assert finish(api,merged_run,expected)["state"]==expected
        child=copy.deepcopy(design);child["id"]="operational-child"
        revision=publish(api,child)
        binding="workflow:"+child["id"]+"@"+revision["basis"]
        for kind in ("Call workflow","Intelligent Dispatch","Managed Agent"):
            parent=copy.deepcopy(design);parent["id"]="operational-parent-"+kind.lower().replace(" ","-")
            parent["callable"]["outcomes"][0]["schema"]={"type":"string"} if kind=="Managed Agent" else {"type":"integer"}
            call=dict(id="invoke",title="Invoke child",kind=kind,text="",value=dict(kind="literal",value="invalid"),tools=[binding],routes=[])
            if kind=="Intelligent Dispatch":call["toolAssignmentIds"]={binding:"child"}
            parent["rows"]=[row("entry","Workflow Input","",[route("done","Done","invoke")]),call]
            ports=api("workflow/manage/contracts",design=parent,activity="invoke")["declaredOutcomes"] if kind!="Managed Agent" else [dict(id="done",label="Done",schema={"type":"string"})]
            for port in ports:
                outcome="response" if kind=="Intelligent Dispatch" and port["id"]=="response" else "done"
                if outcome=="response":parent["callable"]["outcomes"].append(dict(id="response",label="Response",schema={"type":"string"}))
                call["routes"].append(route(port["id"],port["label"],"ret-"+outcome))
                parent["rows"].append(dict(id="ret-"+outcome,title="Return",kind="Return",text="",outcome=outcome,value=ref("ports.invoke."+port["id"]),routes=[route("done","Done","$finish")]))
            if kind=="Intelligent Dispatch":
                call["routes"].append(route("operational","Operational continuation","op-return"))
                parent["rows"].append(dict(id="op-return",title="Propagate",kind="Return",text="",routes=[route("done","Done","$finish")]))
            if kind in ("Intelligent Dispatch","Managed Agent"):
                call["cancellationSources"]=["cancel-parent"]
                destination=call["routes"][0]["to"]
                call["routes"][0]["to"]="cancel-parent"
                parent["rows"].append(row("cancel-parent","Cancel","",[route("done","Done",destination)]))
            publish(api,parent)
            rid=api("run/submit",workflow=parent["id"],input={"value":"start"},idempotencyKey=kind.replace(" ","-"))["runId"]
            result=finish(api,rid,"completed" if kind=="Managed Agent" else "failed")
            child_receipt,=records(api,rid,"children")
            if kind=="Managed Agent":
                tool_result=json.loads(result["result"])
                assert tool_result["status"]=="failure",tool_result
                assert tool_result["failure"]["evidence"]["runId"]==child_receipt["child"],tool_result
            else:
                with sqlite3.connect(state/"orux.db") as db:
                    terminal=json.loads(db.execute("SELECT value FROM block_values WHERE run=? AND name='reply.operation'",(rid,)).fetchone()[0])
                assert terminal["payload"]["evidence"]["runId"]==child_receipt["child"],terminal
    binary=ROOT / "tests/qualification/ModuleAuthoring/bin/Debug/net11.0/ModuleAuthoring"
    with host(state,False,binary=binary) as api:
        background=parallel();background["id"]="running-cancel-join"
        background["rows"][2]=dict(id="left",title="Running operation",kind="Qualification.CooperativeDelay",text="",value=dict(kind="literal",value=60000),
            cancellationSources=["cancel"],routes=[route("Done","Done","join")])
        background["rows"][3]["routes"][0]["to"]="cancel"
        background["rows"].append(row("cancel","Cancel","",[route("done","Done","join")]))
        background["rows"][-2]["value"]=dict(kind="literal",value={"left":"unused","right":"unused"})
        publish(api,background)
        rid=api("run/submit",workflow=background["id"],input={"value":True},idempotencyKey="running-cancel")["runId"]
        question=pending(api,rid,1)[0]
        # The other path must reach human input while the minute-long operation is running.
        answer(api,question)
        assert finish(api,rid,"cancelled")["state"]=="cancelled"
        # A running operation which completes normally retains success even after a request.
        settling=copy.deepcopy(background);settling["id"]="settling-operation"
        settling["rows"][2].update(kind="Qualification.SettlingDelay",value=dict(kind="literal",value=500))
        publish(api,settling)
        rid=api("run/submit",workflow=settling["id"],input={"value":True},idempotencyKey="settling")["runId"]
        question=pending(api,rid,1)[0]
        import time
        time.sleep(.1)
        answer(api,question)
        assert finish(api,rid)["state"]=="completed"
    print("Functional sequence, explicit recovery and strict Join restart passed")


if __name__=="__main__":
    with tempfile.TemporaryDirectory() as state: exercise(Path(state))
