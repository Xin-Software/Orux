# /// script
# dependencies = ["playwright==1.59.0"]
# ///
"""Qualify development restarts/reset and production isolation with a real browser."""

import argparse
from contextlib import contextmanager
import os
from pathlib import Path
import socket
import subprocess
import tempfile
from urllib.error import HTTPError
from urllib.request import Request, urlopen

from playwright.sync_api import sync_playwright, expect


@contextmanager
def running(binary, env, port, dev):
    proc = subprocess.Popen(
        [str(binary), "--no-browser", "--port", str(port), *(["--dev"] if dev else [])],
        env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
    )
    try:
        for line in proc.stdout:
            if line.startswith("http://127.0.0.1:"):
                yield line.strip()
                return
        raise RuntimeError("web client exited without a private launch link")
    finally:
        proc.terminate()
        proc.wait(timeout=15)
        proc.stdout.close()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("web", type=Path)
    parser.add_argument("--chromium")
    args = parser.parse_args()
    binary = args.web.resolve()
    with tempfile.TemporaryDirectory() as root, sync_playwright() as pw:
        env = dict(os.environ, XDG_CONFIG_HOME=root)
        with socket.socket() as sock:
            sock.bind(("127.0.0.1", 0))
            port = sock.getsockname()[1]
        origin = f"http://127.0.0.1:{port}"
        browser = pw.chromium.launch(executable_path=args.chromium)
        try:
            page = browser.new_page()
            errors = []
            page.on("pageerror", lambda error: errors.append(str(error)))
            with running(binary, env, port, True) as entry:
                page.goto(origin)
                expect(page.locator("body")).to_contain_text("Open the private link")
                page.goto(entry)
                expect(page.get_by_role("heading", name="Connections", exact=True)).to_be_visible()
                revision = page.locator('meta[name="orux-web-dev-revision"]').get_attribute("content")
                response = page.reload()
                csp = response.headers["content-security-policy"]
                assert "unsafe-eval" not in csp and "script-src 'self';" in csp
                page.goto(origin + "/connections?navigation=qualification")
                page.go_back()
                expect(page.get_by_role("heading", name="Connections", exact=True)).to_be_visible()
                for headers in [
                    {"Host": "rebind.example"},
                    {"Origin": "http://127.0.0.1:8090"},
                    {"Sec-Fetch-Site": "cross-site"},
                    {"Host": "rebind.example", "X-Forwarded-Host": f"127.0.0.1:{port}"},
                ]:
                    try:
                        urlopen(Request(origin, headers=headers)).close()
                        raise AssertionError(f"invalid boundary accepted: {headers}")
                    except HTTPError as error:
                        assert error.code == 403
                        assert error.read().strip() == b"Local access only"
                try:
                    urlopen(entry).close()
                    raise AssertionError("launch ticket reused")
                except HTTPError as error:
                    assert error.code == 403
            with running(binary, env, port, True):
                page.wait_for_function(
                    "old => document.querySelector('meta[name=\"orux-web-dev-revision\"]')?.content !== old",
                    arg=revision,
                )
                expect(page.get_by_role("heading", name="Connections", exact=True)).to_be_visible()
                # A mutation reaches the application rather than failing cookie/CSRF checks.
                page.get_by_label("Display name", exact=True).fill("Development qualification")
                page.get_by_label("Server address", exact=True).fill("http://remote.test")
                page.get_by_label("API token", exact=True).fill("unused-test-credential-for-development")
                page.get_by_role("button", name="Save and connect", exact=True).click()
                expect(page.locator("main")).to_contain_text("remote connections require HTTPS")
                print("Development auto-reload, authenticated restart, forms and browser boundaries passed.")
            subprocess.run(
                [str(binary), "--dev", "--reset-dev-auth"], env=env, check=True,
                stdout=subprocess.DEVNULL,
            )
            with running(binary, env, port, True) as entry:
                page.goto(origin)
                expect(page.locator("body")).to_contain_text("Open the private link")
                page.goto(entry)
                expect(page.get_by_role("heading", name="Connections", exact=True)).to_be_visible()
            with running(binary, env, port, False) as entry:
                page.goto(origin)
                expect(page.locator("body")).to_contain_text("Open the private link")
                response = page.goto(entry)
                expect(page.get_by_role("heading", name="Connections", exact=True)).to_be_visible()
                assert response.headers["content-security-policy"] == csp
                expect(page.locator('meta[name="orux-web-dev-revision"]')).to_have_count(0)
            with running(binary, env, port, False) as entry:
                page.goto(origin)
                expect(page.locator("body")).to_contain_text("Open the private link")
                page.goto(entry)
                expect(page.get_by_role("heading", name="Connections", exact=True)).to_be_visible()
            assert not errors, errors
            print("Development reset, production credential isolation and unchanged production CSP/authentication passed.")
        finally:
            browser.close()


if __name__ == "__main__":
    main()
