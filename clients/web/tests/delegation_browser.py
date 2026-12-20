"""Verify direct and model delegation controls in the workflow designer."""

import argparse
from contextlib import ExitStack
import os
from pathlib import Path
import subprocess
import tempfile

from playwright.sync_api import expect, sync_playwright

from browser import launch
from workflow_invocation import host, publish, ref, ret, route, row, typed_graph


def draft(api, key, kind, binding):
    activity = dict(row("delegate", kind, "", [route("done", "Done", "ret")]),
                    value=ref("ports.entry.done"), tools=[binding])
    design = typed_graph(key, [activity, ret("ret", "ports.delegate.done")],
                         grants=["workflow/review-agenda"])
    api("workflow/manage/save", id=key, dataVersion=2, design=design)


def configure(page, library, api, key, kind, binding, screenshots):
    page.goto(library + "?id=" + key)
    node = page.locator('.drawflow-node[data-row="delegate"]')
    node.click()
    tools = page.get_by_label("Tools and callable revisions")
    expect(tools).to_have_values([binding])
    direct = kind == "Delegate workflow"
    label = "Named session" if direct else "Independent child session"
    assignment = page.locator("#inspect details").filter(
        has=page.locator("label").filter(has_text=label)
    )
    summary = assignment.locator("summary")
    summary.click()
    session = page.get_by_label(label, exact=True)
    expect(session).not_to_be_checked()
    session.check()
    if assignment.get_attribute("open") is None:
        summary.click()
    name = page.get_by_label("Child session name", exact=True)
    name.fill("agenda-review")
    name.press("Tab")
    if not direct:
        receipt = page.get_by_label("Delegate workflow and return receipt", exact=True)
        expect(receipt).not_to_be_checked()
        receipt.check()
    page.get_by_role("button", name="Save draft", exact=True).click()
    expect(page.locator("#feedback")).to_contain_text("Draft saved")
    saved = api("workflow/manage/get", id=key)["draft"]["design"]["rows"]
    child = next(item for item in saved if item["id"] == "delegate")["childSessions"][binding]
    assert child["name"] == "agenda-review"
    assert child.get("delegate", False) == (not direct)

    page.reload()
    node.click()
    summary.click()
    expect(session).to_be_checked()
    expect(name).to_have_value("agenda-review")
    if not direct:
        expect(receipt).to_be_checked()
    if screenshots:
        summary.scroll_into_view_if_needed()
        top = assignment.bounding_box()
        last_field = name if direct else assignment.get_by_text(
            "Delegate workflow and return receipt", exact=True)
        last = last_field.bounding_box()
        page.screenshot(path=screenshots / f"{key}.png", clip={
            "x": top["x"], "y": top["y"], "width": top["width"],
            "height": last["y"] + last["height"] - top["y"] + 8,
        })


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("web", type=Path)
    parser.add_argument("server", type=Path)
    parser.add_argument("--screenshots", type=Path)
    args = parser.parse_args()
    with ExitStack() as stack:
        root = Path(stack.enter_context(tempfile.TemporaryDirectory()))
        api = stack.enter_context(host(root, True, binary=args.server.resolve()))
        target = typed_graph("review-agenda", [ret("ret", "ports.entry.done")])
        target["title"] = "Review agenda"
        binding = "workflow:review-agenda@" + publish(api, target)["basis"]
        cases = (("delegate-workflow", "Delegate workflow"), ("agent-delegation", "Managed Agent"))
        for key, kind in cases:
            draft(api, key, kind, binding)

        web = launch(stack, [str(args.web.resolve()), "--no-browser", "--port", "0"],
                     env=dict(os.environ, XDG_CONFIG_HOME=str(root)), stdout=subprocess.PIPE, text=True)
        entry = next(line.strip() for line in web.stdout if line.startswith("http://"))
        browser = stack.enter_context(sync_playwright()).chromium.launch()
        page = browser.new_page(viewport={"width": 1360, "height": 960})
        page.set_default_timeout(5000)
        page.goto(entry)
        page.get_by_label("Display name").fill("Local")
        page.get_by_label("Server address").fill(api.base)
        page.get_by_label("API token").fill(api.token)
        page.get_by_role("button", name="Save and connect").click()
        page.get_by_role("link", name="Workflows", exact=True).click()
        library = page.url.split("?")[0]
        for key, kind in cases:
            configure(page, library, api, key, kind, binding, args.screenshots)


if __name__ == "__main__":
    main()
