# /// script
# dependencies = ["playwright==1.59.0"]
# ///
"""Exercise provider setup against a disposable local AI server without sending a real key."""

import argparse
from contextlib import ExitStack
import json
import os
from pathlib import Path
import secrets
import subprocess
import tempfile
import time
from urllib.request import urlopen

from playwright.sync_api import expect, sync_playwright
from browser import free_port, launch


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("web", type=Path)
    parser.add_argument("server", type=Path)
    parser.add_argument("--chromium")
    args = parser.parse_args()
    with ExitStack() as stack:
        root = Path(stack.enter_context(tempfile.TemporaryDirectory()))
        server = args.server.resolve()
        env = dict(os.environ, XDG_CONFIG_HOME=str(root), XDG_DATA_HOME=str(root / "data"),
                   ORUX_WEB_LOCAL_SERVER=str(server))
        for name in ("ORUX_STATE", "ORUX_PORT", "ORUX_TOKEN"):
            env.pop(name, None)
        port = free_port()

        def admin(*options):
            subprocess.run([server, "--admin", *options], env=env, check=True)

        def start():
            proc = launch(stack, [server, "--admin", "run"], env=env)
            for _ in range(150):
                try:
                    with urlopen(f"http://127.0.0.1:{port}/health/ready", timeout=.4):
                        return proc
                except OSError:
                    time.sleep(.1)
            raise RuntimeError("server startup failed")

        admin("setup", "--non-interactive")
        admin("config", "set", "server.port", str(port))
        proc = start()
        web = launch(stack, [args.web.resolve(), "--no-browser", "--port", "0"],
                     env=env, stdout=subprocess.PIPE, text=True)
        entry = next(line.strip() for line in web.stdout if line.startswith("http://"))
        browser = stack.enter_context(sync_playwright()).chromium.launch(executable_path=args.chromium)
        stack.callback(browser.close)
        page = browser.new_page()
        page.set_default_timeout(10000)
        page.goto(entry)
        page.get_by_text("Use local workstation", exact=True).click()
        page.get_by_role("link", name="Create workflow").click()
        page.get_by_label("Workflow ID").fill("provider-picker")
        page.get_by_label("Title", exact=True).fill("Provider picker")
        page.get_by_label("Template").select_option("Conversational agent")
        page.get_by_role("button", name="Create draft").click()
        expect(page.locator("#feedback")).to_contain_text("Saved draft")
        workflow = page.url
        assistant = page.get_by_role("button", name="Managed Agent · Assistant", exact=True)
        provider = page.get_by_role("combobox", name="Provider connection", exact=True)
        discovery = page.get_by_role("button", name="Discover models")
        assistant.click()
        expect(provider.get_by_role("option")).to_have_text(["No provider connections available"])
        expect(discovery).to_be_disabled()
        page.get_by_text("Inference settings", exact=True).click()
        output = page.get_by_label("Maximum output tokens", exact=True)
        expect(output).to_have_attribute("placeholder", "Automatic")
        output.fill("32768")
        output.press("Tab")
        expect(output).to_have_value("32768")
        output.fill("")
        output.press("Tab")
        expect(output).to_have_value("")

        page.get_by_role("link", name="Resources", exact=True).click()
        page.get_by_role("link", name="Providers", exact=True).click()
        first, replacement = secrets.token_hex(32), secrets.token_hex(32)
        page.get_by_label("Connection name").first.fill("primary")
        page.get_by_label("API key", exact=True).fill(first)
        page.get_by_role("button", name="Add provider").click()
        expect(page.get_by_role("status")).to_contain_text("Saved")
        expect(page.get_by_role("link", name="Discover models")).to_have_count(1)
        page.get_by_text("Add OpenAI or a compatible service").click()
        page.get_by_label("Connection name").first.fill("primary")
        page.get_by_label("API key", exact=True).fill(replacement)
        page.get_by_role("button", name="Add provider").click()
        expect(page.get_by_role("alert")).to_contain_text("already exists")
        page.get_by_text("Replace API key for primary").click()
        page.locator('form:has(input[value="key"]) input[name="endpoint"]').evaluate(
            "(field) => field.value = 'https://stale.example/v1/'")
        page.get_by_label("New API key").fill(replacement)
        page.get_by_role("button", name="Save API key").click()
        expect(page.get_by_role("alert")).to_contain_text("Could not save")
        assert first in json.loads((root / "orux/auth.json").read_text())["credentials"].values()
        page.get_by_text("Replace API key for primary").click()
        page.get_by_label("New API key").fill(replacement)
        page.get_by_role("button", name="Save API key").click()
        page.get_by_text("Add Ollama").click()
        page.get_by_label("Connection name").last.fill("local")
        page.get_by_role("button", name="Add provider").click()
        expect(page.get_by_role("heading", name="local", exact=True)).to_be_visible()
        keys = json.loads((root / "orux/auth.json").read_text())["credentials"].values()
        assert replacement in keys and first not in keys
        for value in [first, replacement]:
            assert value not in page.content() and value not in page.url
            assert value not in (root / "orux/config.toml").read_text()
            assert all(value.encode() not in file.read_bytes()
                       for file in (root / "orux-web").rglob("*") if file.is_file())
        assert proc.poll() is None
        expect(page.get_by_role("link", name="Discover models")).to_have_count(2)
        page.goto(workflow)
        assistant.click()
        expect(provider.get_by_role("option")).to_have_text(
            ["Select a provider connection", "local", "primary"]
        )
        expect(provider).to_have_value("")
        provider.focus()
        provider.press("End")
        expect(provider).to_have_value("primary")
        expect(discovery).to_be_enabled()
        provider.press("Tab")
        expect(page.get_by_label("Model identifier", exact=True)).to_be_focused()
        page.get_by_role("button", name="Save draft").click()
        expect(page.locator("#feedback")).to_contain_text("Draft saved")
        page.reload()
        assistant.click()
        expect(provider).to_have_value("primary")

        page.get_by_role("link", name="Resources", exact=True).click()
        page.get_by_role("link", name="Providers", exact=True).click()
        page.get_by_text("Delete primary", exact=True).click()
        confirm = page.get_by_role("button", name="Confirm deletion of primary")
        stale = page.locator('form:has(input[value="delete"]):has(input[value="primary"]) input[name="endpoint"]')
        stale.evaluate("(field) => field.value = 'https://stale.example/v1/'")
        confirm.click()
        expect(page.get_by_role("alert")).to_contain_text("Could not delete")
        expect(page.get_by_role("link", name="Discover models")).to_have_count(2)

        # The administration suite exercises the CLI conflicts. Check their web redirects here.
        for status, message in (("published", "published workflow"), ("unfinished", "unfinished run"),
                                ("dynamic-primary", "selects its provider dynamically")):
            page.goto(page.url.split("?")[0] + f"?type=provider&providerStatus={status}")
            expect(page.get_by_role("alert")).to_contain_text(message)
        warning = page.get_by_role("checkbox", name="I understand that workflows")
        expect(warning).to_be_visible()
        confirm.click()
        expect(warning).to_be_focused()
        warning.check()
        confirm.click()
        expect(page.get_by_role("status")).to_contain_text("Deleted")
        expect(page.get_by_role("link", name="Discover models")).to_have_count(1)
        assert replacement in json.loads((root / "orux/auth.json").read_text())["credentials"].values()
        assert proc.poll() is None
        page.goto(workflow)
        assistant.click()
        expect(provider).to_have_value("primary")
        expect(provider.get_by_role("option", name="primary (unavailable)")).to_have_count(1)
        expect(discovery).to_be_disabled()
        provider.select_option("local")
        expect(provider).to_have_value("local")
        expect(discovery).to_be_enabled()
        print("Provider setup, key replacement and workflow selection passed.")


if __name__ == "__main__":
    main()
