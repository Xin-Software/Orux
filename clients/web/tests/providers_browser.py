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
        page.get_by_role("link", name="Resources", exact=True).click()
        page.get_by_role("link", name="Providers", exact=True).click()
        first, replacement = secrets.token_hex(32), secrets.token_hex(32)
        page.get_by_label("Connection name").first.fill("primary")
        page.get_by_label("API key", exact=True).fill(first)
        page.get_by_role("button", name="Add provider").click()
        expect(page.get_by_role("status")).to_contain_text("Restart")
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
        expect(page.get_by_text("local", exact=True)).to_be_visible()
        keys = json.loads((root / "orux/auth.json").read_text())["credentials"].values()
        assert replacement in keys and first not in keys
        for value in [first, replacement]:
            assert value not in page.content() and value not in page.url
            assert value not in (root / "orux/config.toml").read_text()
            assert all(value.encode() not in file.read_bytes()
                       for file in (root / "orux-web").rglob("*") if file.is_file())
        proc.terminate()
        proc.wait(timeout=10)
        start()
        page.reload()
        expect(page.get_by_role("link", name="Discover models")).to_have_count(2)
        print("Provider creation, key replacement and restart passed.")


if __name__ == "__main__":
    main()
