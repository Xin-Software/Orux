# /// script
# dependencies = ["playwright==1.59.0"]
# ///
"""Qualify the maintained .air.toml workflow: real Air, real browser, real source edits.

Air runs on a temporary copy of clients/web with an isolated XDG_CONFIG_HOME, so the
working tree and the developer's own development authentication are never touched.
"""

import argparse
import os
from pathlib import Path
import queue
import re
import shutil
import signal
import socket
import subprocess
import tempfile
import threading
import time

from playwright.sync_api import sync_playwright, expect

LINK = re.compile(r"^http://127\.0\.0\.1:\d+/open/\w+$")


def listening(port):
    with socket.socket() as sock:
        sock.settimeout(0.5)
        return sock.connect_ex(("127.0.0.1", port)) == 0


def descendants(root):
    parents = {}
    for entry in Path("/proc").iterdir():
        if entry.name.isdigit():
            try:
                parents[int(entry.name)] = int((entry / "stat").read_text().rsplit(")", 1)[1].split()[1])
            except (OSError, IndexError):
                pass
    found, frontier = {root}, [root]
    while frontier:
        parent = frontier.pop()
        for pid, ppid in parents.items():
            if ppid == parent and pid not in found:
                found.add(pid)
                frontier.append(pid)
    return found


def listeners(root):
    pids = descendants(root)
    out = subprocess.run(["ss", "-Hltnp"], capture_output=True, text=True, check=True).stdout
    return sorted({
        line.split()[3] for line in out.splitlines()
        if any(int(pid) in pids for pid in re.findall(r"pid=(\d+),", line))
    })


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--air", default=shutil.which("air") or str(Path.home() / "go/bin/air"))
    parser.add_argument("--port", type=int, default=7332, help="must be free; .air.toml is otherwise used unmodified")
    parser.add_argument("--chromium")
    args = parser.parse_args()
    source = Path(__file__).resolve().parents[1]
    if listening(args.port):
        raise SystemExit(f"port {args.port} is in use; stop the other web client or pass a free --port")
    with tempfile.TemporaryDirectory() as root, sync_playwright() as pw:
        web = Path(root, "web")
        shutil.copytree(source, web, ignore=shutil.ignore_patterns("tmp", "orux-web", "__pycache__", ".venv"))
        config = web / ".air.toml"
        if args.port != 7332:
            config.write_text(config.read_text().replace('"7332"', f'"{args.port}"'))
        env = dict(os.environ, XDG_CONFIG_HOME=str(Path(root, "config")))
        air = subprocess.Popen(
            [args.air], cwd=web, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
            text=True, start_new_session=True,
        )
        lines = queue.Queue()
        log = []

        def pump():
            for line in air.stdout:
                log.append(line)
                lines.put(line.rstrip())

        threading.Thread(target=pump, daemon=True).start()

        def wait_line(predicate, timeout=120):
            deadline = time.monotonic() + timeout
            while time.monotonic() < deadline:
                try:
                    line = lines.get(timeout=1)
                except queue.Empty:
                    continue
                if predicate(line):
                    return line
            raise AssertionError("Air output timed out:\n" + "".join(log[-40:]))

        def edit(path, old, new):
            p = web / path
            text = p.read_text()
            assert old in text, (path, old)
            p.write_text(text.replace(old, new, 1))

        def revision(page):
            return page.locator('meta[name="orux-web-dev-revision"]').get_attribute("content")

        def reloaded(page, old):
            # A full reload drops the window marker and the new process serves a new revision.
            page.wait_for_function(
                "old => !window.__airProbe && document.querySelector('meta[name=\"orux-web-dev-revision\"]')?.content"
                " && document.querySelector('meta[name=\"orux-web-dev-revision\"]').content !== old",
                arg=old, timeout=120_000,
            )
            expect(page.locator("body")).not_to_contain_text("Open the private link")
            page.evaluate("window.__airProbe = true")

        browser = pw.chromium.launch(executable_path=args.chromium)
        try:
            entry = wait_line(lambda line: bool(LINK.match(line)))
            assert any("DEVELOPMENT MODE" in line for line in log), "development banner missing"
            origin = f"http://127.0.0.1:{args.port}"
            page = browser.new_page()
            problems = []
            page.on("pageerror", lambda error: problems.append(str(error)))
            page.on("console", lambda m: "Content Security Policy" in m.text and problems.append(m.text))
            page.goto(origin)
            expect(page.locator("body")).to_contain_text("Open the private link")
            page.goto(entry)
            expect(page.get_by_role("heading", name="Connections", exact=True)).to_be_visible()
            page.evaluate("window.__airProbe = true")
            print("Initial authentication through the printed private link: passed")

            sockets = listeners(air.pid)
            assert sockets == [f"127.0.0.1:{args.port}"], f"unexpected listeners: {sockets}"
            print(f"Listeners: {sockets} (loopback only, no Air proxy): passed")

            old = revision(page)
            edit("main.go", 'var version = "dev"', 'var version = "dev-air-go-probe"')
            wait_line(lambda line: "Orux Web dev-air-go-probe" in line)
            reloaded(page, old)
            print("Go change: rebuilt, restarted and browser reloaded while authenticated: passed")

            old = revision(page)
            edit("templates/layout.html", "Skip to workspace</a>", "Skip to workspace (air html probe)</a>")
            reloaded(page, old)
            expect(page.locator("a.skip")).to_have_text("Skip to workspace (air html probe)")
            print("HTML template change visible automatically: passed")

            old = revision(page)
            (web / "static/app.css").write_text((web / "static/app.css").read_text() + "\nbody { outline: 3px solid rgb(1, 2, 3); }\n")
            reloaded(page, old)
            assert page.evaluate("getComputedStyle(document.body).outlineColor") == "rgb(1, 2, 3)"
            print("CSS change visible automatically: passed")

            old = revision(page)
            (web / "static/app.mjs").write_text((web / "static/app.mjs").read_text() + '\ndocument.documentElement.dataset.airProbe = "mjs";\n')
            reloaded(page, old)
            expect(page.locator("html")).to_have_attribute("data-air-probe", "mjs")
            print("JavaScript module change visible automatically: passed")

            old = revision(page)
            (web / "air_probe.go").write_text("package main\n\nvar broken = \n")
            wait_line(lambda line: "failed to build" in line.lower() or "build failed" in line.lower())
            deadline = time.monotonic() + 15
            while listening(args.port) and time.monotonic() < deadline:
                time.sleep(0.2)
            assert not listening(args.port), "outdated binary still serving after a failed build"
            print("Failed build stops the outdated binary: passed")
            (web / "air_probe.go").unlink()
            reloaded(page, old)
            print("Recovered build reloads the browser without a new private link: passed")

            # Ordinary forms still pass cookie and CSRF checks after the restarts.
            page.goto(origin + "/connections")
            page.get_by_label("Display name", exact=True).fill("Air qualification")
            page.get_by_label("Server address", exact=True).fill("http://remote.test")
            page.get_by_label("API token", exact=True).fill("unused-test-credential-for-development")
            page.get_by_role("button", name="Save and connect", exact=True).click()
            expect(page.locator("main")).to_contain_text("remote connections require HTTPS")
            print("Form submission after restarts: passed")
            assert not problems, problems
            print("No page errors or CSP violations: passed")
        finally:
            browser.close()
            os.killpg(air.pid, signal.SIGINT)
            try:
                air.wait(timeout=20)
            except subprocess.TimeoutExpired:
                os.killpg(air.pid, signal.SIGKILL)
                raise
        assert not (web / "tmp").exists(), "Air left its temporary build directory"
        print("Air exit removed its temporary build directory: passed")


if __name__ == "__main__":
    main()
