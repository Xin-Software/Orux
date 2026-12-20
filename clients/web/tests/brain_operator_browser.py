"""Check Brain operator controls through Chromium and the running AI host."""

import argparse
from contextlib import ExitStack
import os
from pathlib import Path
import subprocess
import tempfile

from playwright.sync_api import expect, sync_playwright

from brain import provider, wait
from browser import launch
from commitments import delivered
from workflow_invocation import host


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
        reviewAt="2099-01-01T00:00:00Z", eventId="result",
        prediction="The restore fails.", confidence=60,
    ))
    api("brain/send", conversationId="results", eventId="result", text="The restore succeeded.")
    delivered(api, "request")
    summary = page.get_by_text("Promises", exact=True)
    summary.click()
    summary.click()
    card = page.locator("#brain-promises").get_by_role("article").filter(has_text="Inspect the backup")
    expect(card).to_contain_text("The restore succeeded.")
    card.get_by_role("button", name="Contradict prediction").click()
    expect(card).to_contain_text("Evaluation · contradicted")
    expect(card).to_contain_text("The restore fails.")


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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("web", type=Path)
    parser.add_argument("server", type=Path)
    parser.add_argument("--screenshots", type=Path)
    parser.add_argument("--learning", action="store_true")
    args = parser.parse_args()
    with ExitStack() as stack:
        root = Path(stack.enter_context(tempfile.TemporaryDirectory()))
        if args.learning:
            options = {"respond": lambda stimulus: (
                '{"belief":"Keep a verified backup.","opposed":["request"]}'
                if stimulus["source"] == "consolidation" else stimulus["message"]
            )}
        else:
            options = {}
        configuration, _ = stack.enter_context(provider(root, **options))
        api = stack.enter_context(host(root, True, binary=args.server.resolve(), configuration=configuration))
        api("brain/setup", identity="Atlas", instructions="Coordinate incident reviews.", model="check")
        api("brain/send", conversationId="review", eventId="migration", text="Verify database migration")
        wait(api, "review", "migration")
        api("brain/promise", id="migration", promise=dict(
            objective="Report migration results", criteria="Backup verification passes",
            reviewAt="2099-01-01T00:00:00Z", eventId="backup",
            prediction="The backup passes on the first attempt.", confidence=85,
        ))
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
        check_contexts(page, args.screenshots)
        check_promises(page, api, args.screenshots)
        check_evaluation(page, api)
        if args.learning:
            check_beliefs(page, api, args.screenshots)


if __name__ == "__main__":
    main()
