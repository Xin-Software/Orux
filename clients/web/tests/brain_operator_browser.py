"""Check Brain operator controls through Chromium and the running AI host."""

import argparse
import json
from contextlib import ExitStack
import os
from pathlib import Path
import subprocess
import tempfile
import time

from playwright.sync_api import expect, sync_playwright

from brain import delivered, provider, wait
from browser import launch
from workflow_invocation import host, publish as publish_fixture


def check_contexts(page, screenshots):
    expect(page.get_by_role("button", name="Send", exact=True)).to_be_enabled()
    page.get_by_text("Working contexts", exact=True).click()
    panel = page.locator("#brain-contexts")
    original = panel.get_by_role("article").filter(has_text="Verify database migration")
    expect(original).to_contain_text("detailed")
    page.get_by_label("Context", exact=True).select_option("review")
    page.get_by_role("button", name="Use context").click()
    expect(panel.get_by_role("status")).to_have_text("Context selected for this conversation.")
    page.get_by_label("Message", exact=True).fill("Check the backup.")
    page.get_by_role("button", name="Send", exact=True).click()
    expect(page.get_by_role("log")).to_contain_text("handled", timeout=15000)
    page.get_by_text("Working contexts", exact=True).click()
    expect(original).to_contain_text("Revision 2")
    original.get_by_role("button", name="Reduce detail").click()
    expect(original).to_contain_text("reduced")
    page.get_by_label("Maximum contexts").fill("4")
    page.get_by_label("Maximum detail bytes").fill("16384")
    page.get_by_role("button", name="Apply limits").click()
    expect(panel.get_by_role("status")).to_have_text("Limits applied.")
    if screenshots:
        panel.screenshot(path=screenshots / "brain-contexts.png")


def check_promises(page, api, screenshots):
    page.get_by_text("Promises", exact=True).click()
    panel = page.locator("#brain-promises")
    promise = panel.get_by_role("article").filter(has_text="Report migration results")
    expect(promise).to_contain_text("Backup verification passes")
    expect(promise).to_contain_text("No observation")
    expect(promise.get_by_role("button", name="Confirm prediction")).to_have_count(0)
    expect(promise.get_by_role("link", name="Original conversation")).to_be_visible()
    expect(promise.get_by_role("link", name="Source execution")).to_be_visible()
    if screenshots:
        panel.screenshot(path=screenshots / "brain-promises.png")
    promise.get_by_role("button", name="Release promise").click()
    expect(promise).to_contain_text("released")
    assert api("brain/promises", id="migration")[0]["state"] == "released"


def check_evaluation(page, api):
    api("brain/send", conversationId="inspection", eventId="request", text="Inspect the backup")
    wait(api, "inspection", "request")
    api("brain/promise", id="request", promise=dict(
        objective="Inspect the backup", criteria="The backup restores",
        eventId="result",
        prediction="The restore fails.", confidence=60,
    ))
    api("brain/send", conversationId="results", eventId="result", text="The restore succeeded.")
    delivered(api, "request")
    summary = page.get_by_text("Promises", exact=True)
    summary.click()
    summary.click()
    card = page.locator("#brain-promises").get_by_role("article").filter(has_text="Inspect the backup")
    expect(card).to_contain_text("Trigger event result")
    expect(card).not_to_contain_text("Review at")
    expect(card).to_contain_text("The restore succeeded.")
    card.get_by_role("button", name="Contradict prediction").click()
    expect(card).to_contain_text("Evaluation · contradicted")
    expect(card).to_contain_text("The restore fails.")


def check_late_evaluation(page, api, screenshots):
    api("brain/promise", id="delayed", sourceEventId="request", promise=dict(
        objective="Verify delayed backup", criteria="Backup restores", prediction="Restore passes",
        confidence=80, reviewAt="2020-01-01T00:00:00Z", eventId="delayed-result"))
    original = delivered(api, "delayed")
    api("brain/send", conversationId="results", eventId="delayed-result", text="Restore failed.")
    wait(api, "results", "delayed-result")
    for _ in range(200):
        record, = api("brain/promises", id="delayed")
        if record.get("reconsiderationState") == "handled":
            break
        time.sleep(.05)
    summary = page.get_by_text("Promises", exact=True)
    summary.click()
    summary.click()
    card = page.locator("#brain-promises article").filter(has_text="Verify delayed backup")
    expect(card).to_contain_text("Internal review · handled")
    expect(card.get_by_role("link", name="Internal review execution")).to_be_visible()
    if screenshots:
        card.screenshot(path=screenshots / "brain-late-review.png")
    card.get_by_role("button", name="Withdraw prediction").click()
    expect(card).to_contain_text("released")
    expect(card.get_by_role("button", name="Confirm prediction")).to_have_count(0)
    assert api("brain/promises", id="delayed")[0]["delivery"] == original["delivery"]


def check_beliefs(page, api, screenshots):
    page.get_by_text("Beliefs", exact=True).click()
    panel = page.locator("#brain-beliefs")
    panel.get_by_label("Topic").fill("migration")
    panel.get_by_label("Evidence event IDs").fill("migration request")
    panel.get_by_role("button", name="Compare evidence").click()
    card = panel.get_by_role("article")
    expect(card).to_be_visible()
    delivered_belief = api("brain/beliefs", topic="migration")[0]
    for _ in range(100):
        if delivered_belief["state"] != "pending":
            break
        page.wait_for_timeout(50)
        delivered_belief = api("brain/beliefs", topic="migration")[0]
    panel.get_by_role("button", name="Find beliefs").click()
    expect(card).to_contain_text("Keep a verified backup.")
    expect(card).to_contain_text("Contrary evidence · request")
    if screenshots:
        panel.screenshot(path=screenshots / "brain-beliefs.png")
    card.get_by_role("button", name="Approve belief").click()
    expect(card).to_contain_text("approved")


def check_strategies(page, api, requests, screenshots):
    page.get_by_text("Workflow and recovery", exact=False).click()
    page.get_by_role("link", name="Open workflow designer").click()
    page.set_viewport_size({"width": 1440, "height": 1340})

    def select(title):
        page.locator(".drawflow-node").filter(has=page.get_by_text(title, exact=True)).click()

    mode = page.get_by_label("Editor mode", exact=True)
    mode.select_option("advanced")
    select("Reason and act")
    shell = page.get_by_label("Brain Shell", exact=True)
    expect(shell).to_be_checked()
    shell.evaluate("input => input.scrollIntoView({block: 'center'})")
    if screenshots:
        page.screenshot(path=screenshots / "brain-shell.png")
    shell.uncheck()
    select("Inspect working contexts")
    method = page.get_by_label("method", exact=True)
    binding = page.get_by_label("Activity input binding", exact=True)
    expect(method).to_have_value("catalogue")
    expect(binding).to_have_value("ports.entry.done")
    method.fill("history")
    binding.select_option("input")
    page.get_by_role("button", name="Save draft", exact=True).click()
    expect(page.locator("#feedback")).to_contain_text("Draft saved")
    page.reload()
    select("Reason and act")
    expect(shell).not_to_be_checked()
    shell.check()
    select("Inspect working contexts")
    expect(method).to_have_value("history")
    expect(binding).to_have_value("input")
    method.fill("catalogue")
    binding.select_option("ports.entry.done")
    select("Select context and recall evidence")
    order = page.get_by_label("evidenceOrder", exact=True)
    expect(order).to_have_value("document,note,belief")
    if screenshots:
        page.screenshot(path=screenshots / "brain-evidence-order.png")
    order.fill("belief,document,note")

    model = page.get_by_label("Model identifier", exact=True)
    instructions = page.get_by_label("Instructions", exact=True)
    select("Evaluate prediction")
    instructions.fill("Check for contradictory evidence. " + instructions.input_value())
    select("Reflect and consolidate")
    model.fill("reflection")
    instructions.fill("Preserve every correction. " + instructions.input_value())
    select("Direct attention")
    model.fill("attention")
    instructions.fill("Group conversations by project. " + instructions.input_value())
    page.get_by_role("button", name="Publish", exact=True).click()
    expect(page.locator("#feedback")).to_contain_text("Published")
    page.reload()
    mode.select_option("default")
    select("Select context and recall evidence")
    expect(order).to_have_value("belief,document,note")
    select("Evaluate prediction")
    assert instructions.input_value().startswith("Check for contradictory evidence.")
    if screenshots:
        page.screenshot(path=screenshots / "brain-judgement.png")
    select("Reflect and consolidate")
    expect(model).to_have_value("reflection")
    assert instructions.input_value().startswith("Preserve every correction.")
    if screenshots:
        instructions.evaluate("field => field.scrollIntoView({block: 'center'})")
        page.screenshot(path=screenshots / "brain-reflection.png")
    select("Direct attention")
    expect(model).to_have_value("attention")
    assert instructions.input_value().startswith("Group conversations by project.")
    if screenshots:
        page.screenshot(path=screenshots / "brain-strategies.png")
    page.get_by_role("link", name="Brain", exact=True).click()
    page.get_by_text("Workflow and recovery", exact=False).click()
    with page.expect_navigation():
        page.get_by_role("button", name="Review published version").click()
    api("brain/send", conversationId="planning", eventId="timing", text="Correction: deploy at 21:00.")
    wait(api, "planning", "timing")
    requests.clear()
    api("brain/send", conversationId="planning", eventId="plans", text="Review tonight's deployment.")
    wait(api, "planning", "plans")
    attention, reason, reflection = requests
    assert "Group conversations by project." in str(attention)
    assert "Preserve every correction." in str(reflection)
    assert "Group conversations by project." not in str(reason)
    assert "Preserve every correction." not in str(reason)
    planning = next(c for c in api("brain/contexts") if c["id"] == "planning")
    assert planning["cue"] == "Deploy at 21:00."

    # Explicit adoption creates a separate draft, preserving the edited coordinator.
    original = api("brain/status")["version"]
    design = api("workflow/manage/get", id="orux-brain")["draft"]["design"]
    page.get_by_text("Workflow and recovery", exact=False).click()
    if screenshots:
        page.locator("#brain-template").screenshot(path=screenshots / "brain-adopt.png")
    page.get_by_role("button", name="Create callable brain draft").click()
    expect(page.locator(".drawflow-node").filter(has_text="Orient")).to_be_visible(timeout=15000)
    assert api("brain/status")["version"] == original
    assert api("workflow/manage/get", id="orux-brain")["draft"]["design"] == design
    candidate = api("workflow/manage/get", id="my-brain")
    assert not candidate.get("published")
    assert any("workflow:reflect@" in key for row in candidate["draft"]["design"]["rows"]
               for key in (row.get("tools") or []))


def check_library(page, api, screenshots):
    # The default coordinator no longer binds Reflect. Install it for the revision test.
    reflect = publish_fixture(api, api("brain/template", capability="reflect"))["basis"]
    draft = api("workflow/manage/get", id="orux-brain")["draft"]
    design = draft["design"]
    reason = next(row for row in design["rows"] if row["id"] == "reason")
    reason["tools"].append("workflow:reflect@" + reflect)
    publish_fixture(api, design, draft["revision"])
    page.get_by_text("Workflow and recovery", exact=False).click()
    page.get_by_role("link", name="Open workflow designer").click()
    page.set_viewport_size({"width": 1440, "height": 1080})
    coordinator = page.url
    original = api("brain/status")["version"]

    def select(title):
        page.locator(".drawflow-node").filter(has=page.get_by_text(title, exact=True)).click()

    def publish():
        page.get_by_role("button", name="Publish", exact=True).click()
        expect(page.locator("#feedback")).to_contain_text("Published", timeout=15000)

    def pins():
        design = api("workflow/manage/get", id="orux-brain")["draft"]["design"]
        return next(row["tools"] for row in design["rows"] if row["kind"] == "Custom Agent")

    before = pins()
    select("Reason and act")
    instructions = page.get_by_label("Instructions", exact=True)
    manager = page.get_by_label("Context management workflow", exact=True)
    pin = "workflow:manage-context@" + api("workflow/manage/get", id="manage-context")["published"]
    expect(manager).to_have_value(pin)
    expect(page.get_by_label("Use context size preferences", exact=True)).to_be_checked()
    expect(page.get_by_label("Preferred input tokens", exact=True)).to_have_value("")
    expect(page.get_by_text("conversation share (%)", exact=True)).to_have_count(0)
    expect(page.get_by_label("Brain Shell", exact=True)).to_be_checked()
    if screenshots:
        page.screenshot(path=screenshots / "brain-callable.png")
    page.goto(coordinator.split("?")[0] + "?id=reflect")
    select("Reflect")
    page.get_by_label("Model identifier", exact=True).fill("reflection")
    instructions.fill("Investigate conflicting receipts. " + instructions.input_value())
    publish()
    page.reload()
    select("Reflect")
    expect(page.get_by_label("Model identifier", exact=True)).to_have_value("reflection")
    assert instructions.input_value().startswith("Investigate conflicting receipts.")
    if screenshots:
        instructions.evaluate("field => field.scrollIntoView({block: 'center'})")
        page.screenshot(path=screenshots / "brain-callable-reflect.png")
    assert pins() == before
    page.goto(coordinator)
    select("Reason and act")
    tools = page.get_by_label("Tools and callable revisions", exact=True)
    revision = api("workflow/manage/get", id="reflect")["published"]
    updated = [("workflow:reflect@" + revision if key.startswith("workflow:reflect@") else key)
               for key in before]
    assert updated != before
    tools.select_option(updated)
    expect(manager).to_have_value(pin)
    publish()
    assert sorted(pins()) == sorted(updated)
    assert api("brain/status")["version"] == original
    page.get_by_role("link", name="Brain", exact=True).click()
    page.get_by_text("Workflow and recovery", exact=False).click()
    with page.expect_navigation():
        page.get_by_role("button", name="Review published version").click()
    assert api("brain/status")["version"] == api("workflow/manage/get", id="orux-brain")["published"]


def respond(turn):
    if turn.get("stage") == "prediction":
        return json.dumps(dict(evaluation="unknown", explanation="Await verification."))
    if turn.get("stage") == "attention":
        return json.dumps(dict(contextId=turn["conversationId"]))
    if turn.get("stage") == "reflection":
        context = turn["context"]
        assert context["turns"][0]["message"] == "Correction: deploy at 21:00."
        return json.dumps(dict(contextId="planning", expectedRevision=context["revision"],
                               events=["timing"], level="condensed",
                               summary="Deploy at 21:00.", learning=[]))
    if turn.get("source") == "consolidation":
        return '{"belief":"Keep a verified backup.","opposed":["request"]}'
    if turn["message"] == "Review tonight's deployment.":
        return json.dumps(dict(disposition="handled", reply="Recorded", reflect="planning"))
    return turn["message"]


def check_discovery(page, api, screenshots):
    from brain import until
    from explore import collection

    panel = page.locator("#brain-discovery")
    def click(label):
        panel.get_by_role("button", name=label, exact=True).click()

    def capture(name):
        if screenshots:
            panel.screenshot(path=screenshots / ("discovery-" + name + ".png"))

    panel.locator(":scope > summary").click()
    expect(panel.locator("[data-install]")).to_be_hidden()
    expect(panel.locator("[data-state]")).to_contain_text("Enabled · 24 requests per hour")
    assert not api("brain/discovery")["paused"]
    click("Pause Discovery")
    expect(panel.locator("[data-state]")).to_contain_text("Paused")
    version = api("brain/discovery")["version"]
    assert api("brain/discovery")["intake"] == "automatic"
    panel.get_by_text("Workflow and limits").click()
    panel.get_by_label("Discovery intake").select_option("agent")
    until(lambda: api("brain/discovery")["intake"] == "agent")
    panel.get_by_label("Discovery intake").select_option("automatic")
    until(lambda: api("brain/discovery")["intake"] == "automatic")
    expect(panel.get_by_label("Discovery intake")).to_be_enabled()
    panel.get_by_label("Requests per hour").fill("0")
    click("Apply limit")
    expect(panel.locator("[data-state]")).to_contain_text("0 requests")
    click("Resume Discovery")
    expect(panel.locator("[data-state]")).to_contain_text("Waiting for budget")
    click("Review Discovery revision")
    expect(panel.locator("[data-state]")).to_contain_text("Paused")
    assert api("brain/discovery")["version"] == version
    panel.get_by_label("Requests per hour").fill("12")
    click("Apply limit")
    expect(panel.locator("[data-state]")).to_contain_text("12 requests")
    capture("limits")
    panel.get_by_text("Workflow and limits").click()
    for key in ("release", "seed"):
        api("brain/send", conversationId="a", eventId=key, text="Review the packaging history.")
        origin = wait(api, "a", key)
    click("Refresh")
    expect(panel.locator("[data-items]")).to_contain_text("release")
    assert all(i["state"] == "pending" for i in api("brain/discovery")["items"])
    panel.locator("article").filter(has_text="seed").get_by_text("Discard").click()
    expect(panel.locator("[data-items]")).to_contain_text("discarded")
    panel.get_by_text("Explore sources", exact=True).click()
    reference = api("document/save", **collection(api, origin["runId"]), payload={"body": "Local handbook"})
    panel.get_by_label("Document ID").fill(reference["id"])
    panel.get_by_label("Revision", exact=True).fill("1")
    click("Allow source")
    expect(panel.locator("[data-sources]")).to_contain_text(reference["id"])
    capture("sources")
    click("Revoke")
    expect(panel.locator("[data-sources]")).to_contain_text("No approved sources.")
    panel.get_by_text("Explore sources", exact=True).click()
    click("Resume Discovery")
    until(lambda: any(i["state"] == "done" for i in api("brain/discovery")["items"]))
    click("Pause Discovery")
    expect(panel.locator("[data-state]")).to_contain_text("Paused")
    panel.get_by_text("Item resource use").click()
    expect(panel.locator("[data-items]")).to_contain_text("Reported tokens")
    expect(panel.locator("[data-items]")).to_contain_text("Weekly allowance remaining")
    expect(panel.locator("[data-items]")).to_contain_text("Operating")
    expect(panel.locator("[data-items]")).to_contain_text("Absolute ceiling")
    capture("queue")
    panel.get_by_text("Resource use", exact=True).click()
    expect(panel.locator("[data-runs]")).to_contain_text("orux-discovery")
    panel.get_by_label("Layer").select_option("foreground")
    expect(panel.locator("[data-runs]")).to_contain_text("orux-brain")
    expect(panel.locator("[role=status]")).to_have_text("")


def discovery_chat(request):
    from brain import call
    message = request["messages"][-1]
    if message["role"] != "tool":
        turn = json.loads(message["content"])
        if turn["stage"] == "operator":
            return call("attend", contextId=turn["eventId"])
    return dict(role="assistant", content="Done")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("web", type=Path)
    parser.add_argument("server", type=Path)
    parser.add_argument("--screenshots", type=Path)
    parser.add_argument("--learning", action="store_true")
    parser.add_argument("--host-profile", action="store_true")
    parser.add_argument("--callable", action="store_true")
    parser.add_argument("--discovery", action="store_true")
    args = parser.parse_args()
    with ExitStack() as stack:
        root = Path(stack.enter_context(tempfile.TemporaryDirectory()))
        configuration, requests = stack.enter_context(provider(
            root, respond=respond, chat=discovery_chat if args.discovery else None))
        if args.discovery:
            from weekly import configure
            configuration = configure(root, configuration, 1000000, operatingTokens=500000)
        if args.host_profile:
            import pwd
            project = root / "project"
            project.mkdir()
            configuration.update(Brain__HostAccount=pwd.getpwuid(os.getuid()).pw_name,
                                 Brain__HostDirectory=str(project))
        profiles = Path(configuration["ORUX_MODEL_PROFILES"])
        original, = json.loads(profiles.read_text())
        profiles.write_text(json.dumps([original, dict(original, Id="attention"),
                                        dict(original, Id="reflection")]))
        api = stack.enter_context(host(root, True, binary=args.server.resolve(), configuration=configuration))
        web = launch(stack, [str(args.web.resolve()), "--no-browser", "--port", "0"],
                     env=dict(os.environ, XDG_CONFIG_HOME=str(root)), stdout=subprocess.PIPE, text=True)
        entry = next(line.strip() for line in web.stdout if line.startswith("http://"))
        browser = stack.enter_context(sync_playwright()).chromium.launch()
        page = browser.new_page(viewport={"width": 1230, "height": 900})
        page.set_default_timeout(5000)
        page.goto(entry)
        page.get_by_label("Display name").fill("Local")
        page.get_by_label("Server address").fill(api.base)
        page.get_by_label("API token").fill(api.token)
        page.get_by_role("button", name="Save and connect").click()
        page.on("dialog", lambda dialog: dialog.accept())
        page.get_by_role("link", name="Brain", exact=True).click()
        profile = page.get_by_label("Execution profile", exact=True)
        available = [p["profile"] for p in api("brain/profiles") if p["available"]]
        if not args.callable and not args.discovery:
            # Exercise adoption from an existing installation.
            api("brain/setup", identity="Atlas", model="check",
                instructions="Coordinate incident reviews.", profile="none")
            page.reload()
            assert not api("brain/discovery")["configured"]
        else:
            expect(page.get_by_label("Brain template")).to_have_count(0)
            expect(page.locator("[name=historyLimit], [name=recallLimit]")).to_have_count(0)
            learning = page.get_by_label("Learn in the background")
            expect(learning).to_be_checked()
            if args.callable:
                learning.uncheck()
            page.get_by_label("Identity", exact=True).fill("Atlas")
            page.get_by_label("Instructions", exact=True).fill("Coordinate incident reviews.")
            page.get_by_label("Model", exact=True).fill("check")
            expect(profile).to_have_value("host" if "host" in available else "none")
            if args.host_profile:
                expect(profile).to_have_value("host")
                details = page.locator("#brain-profile-details")
                expect(details).to_contain_text(str(project))
                expect(details).to_contain_text(configuration["Brain__HostAccount"])
            profile.select_option("none")
            expect(page.locator("#brain-profile-details")).to_contain_text("No Shell")
            if args.screenshots:
                page.locator("#brain-setup").screenshot(path=args.screenshots / "brain-setup.png")
            with page.expect_navigation():
                page.get_by_role("button", name="Set up brain").click()
            status = api("brain/status")
            assert status["configured"] and "recallLimit" not in status and "historyLimit" not in status
            assert api("brain/discovery")["configured"] == args.discovery
        if args.discovery:
            check_discovery(page, api, args.screenshots)
            return
        if args.callable:
            landing = page.url
            page.get_by_label("Message", exact=True).fill("First Aurora, second Beacon.")
            with page.expect_navigation():
                page.get_by_role("button", name="Send", exact=True).click()
            expect(page.get_by_role("log")).to_contain_text("handled", timeout=15000)
            page.goto(landing)
            expect(page.get_by_role("log")).to_contain_text("second Beacon")
            page.get_by_role("link", name="New conversation").click()
            expect(page.get_by_role("log")).to_be_empty()
            page.goto(landing)
            expect(page.get_by_role("log")).to_contain_text("second Beacon")
            check_library(page, api, args.screenshots)
            return
        version = api("brain/status")["version"]
        for target in [p for p in available if p != "none"] + ["none"]:
            page.get_by_text("Workflow and recovery", exact=False).click()
            profile.select_option(target)
            with page.expect_navigation():
                page.get_by_role("button", name="Apply profile").click()
            status = api("brain/status")
            assert status["profile"] == target and status["version"] == version
        api("brain/send", conversationId="review", eventId="migration", text="Verify database migration")
        wait(api, "review", "migration")
        api("brain/promise", id="migration", promise=dict(
            objective="Report migration results", criteria="Backup verification passes",
            reviewAt="2099-01-01T00:00:00Z", eventId="backup",
            prediction="The backup passes on the first attempt.", confidence=85,
        ))
        page.reload()
        check_contexts(page, args.screenshots)
        check_promises(page, api, args.screenshots)
        check_evaluation(page, api)
        if args.learning:
            if args.host_profile:
                check_late_evaluation(page, api, args.screenshots)
            check_beliefs(page, api, args.screenshots)
        check_strategies(page, api, requests, args.screenshots)


if __name__ == "__main__":
    main()
