# /// script
# dependencies = ["playwright==1.59.0"]
# ///
"""Browser qualification using supplied independent production executables."""

import re
import argparse
from contextlib import ExitStack
import os
import json
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import secrets
import socket
import subprocess
import tempfile
import time
from urllib.request import urlopen
from session_browser import check_brain, check_memory, create_session
from playwright.sync_api import sync_playwright, expect


class Model(BaseHTTPRequestHandler):
    allow_reply = threading.Event()
    allow_reply.set()

    def log_message(self, *args):
        pass

    def send_json(self, body, status=200):
        data = json.dumps(body).encode()
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        self.send_json({"data": [{"id": "test-chat", "context_length": 8192, "max_output_tokens": 2048}]})

    def do_POST(self):
        query = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        self.allow_reply.wait(timeout=15)
        if query["messages"][-1]["content"] == "Simulate rate limit":
            self.send_json({"error": {"message": "Synthetic rate limit"}}, 429)
            return
        self.send_json(
            {
                "id": "test",
                "object": "chat.completion",
                "created": 1,
                "model": query["model"],
                "choices": [
                    {
                        "index": 0,
                        "message": {"role": "assistant", "content": "Recorded reply\n\n" * 80},
                        "finish_reason": "stop",
                    }
                ],
                "usage": {
                    "prompt_tokens": 8,
                    "completion_tokens": 2,
                    "total_tokens": 10,
                },
            }
        )


def free_port():
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        return sock.getsockname()[1]


def launch(stack, args, **kwargs):
    proc = subprocess.Popen(args, **kwargs)

    def stop():
        proc.terminate()
        proc.wait(timeout=15)

    stack.callback(stop)
    return proc


def expect_friendly_date(locator):
    expect(locator).to_have_attribute("datetime", re.compile(r"^\d{4}-\d{2}-\d{2}T"))
    expect(locator).not_to_have_text(re.compile(r"^\d{4}-\d{2}-\d{2}T"))
    expect(locator).to_contain_text(re.compile(r"\b\d{4}\b"))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("web", type=Path)
    parser.add_argument("server", type=Path)
    parser.add_argument("--screenshots", type=Path)
    parser.add_argument("--tool-fixtures", action="store_true", help="Exercise the independent registered-tool testing journey")
    parser.add_argument("--chromium")
    parser.add_argument("--dev", action="store_true", help="qualify development mode with the same server/API/live journeys")
    parser.add_argument("--tls-gateway", type=Path)
    parser.add_argument("--without-model-prompts", action="store_true", help="qualify a server predating model prompt capture")
    parser.add_argument("--module", action="store_true")
    parser.add_argument("--functional", action="store_true")
    parser.add_argument(
        "--without-topology",
        action="store_true",
        help="qualify a previous release without execution-topology",
    )
    args = parser.parse_args()
    with ExitStack() as stack:
        root = Path(stack.enter_context(tempfile.TemporaryDirectory()))
        api_token = secrets.token_hex(32)
        port = free_port()
        endpoint = f"http://127.0.0.1:{port}"
        log = stack.enter_context((root / "server.log").open("w"))
        env = dict(
            os.environ,
            ORUX_STATE=str(root / "state"),
            ORUX_WORKFLOWS=str(root / "workflows"),
            ORUX_TOKEN=api_token,
            ORUX_PORT=str(port),
            ORUX_PROVIDER="fixture",
        )
        endpoint_fixture = ThreadingHTTPServer(("127.0.0.1", 0), Model)
        threading.Thread(target=endpoint_fixture.serve_forever, daemon=True).start()
        stack.callback(endpoint_fixture.server_close)
        stack.callback(endpoint_fixture.shutdown)
        env.update(
            Connections__testing__type="ollama",
            Connections__testing__base_url=f"http://127.0.0.1:{endpoint_fixture.server_port}/v1",
        )
        host_args = ["--grant"] if args.module else []
        if args.tool_fixtures:
            env["ORUX_TEST_TOOLS"] = "1"
            env["XDG_CONFIG_HOME"] = str(root / "host-config")
            def admin(*options):
                subprocess.run([args.server.resolve(), "--admin", *options], env=env, cwd=root, check=True, stdout=log, stderr=log)
            admin("setup", "--non-interactive")
            admin("workspace", "create", "lab")
            home = root / "home"
            home.mkdir(mode=0o700)
            admin("environment", "register", "dev", home)
            config = root / "host-config/orux/config.toml"
            with config.open("a") as file:
                file.write('\n[access]\ngrants=["tool/calculate_statistics","tool/uppercase","tool/count_words","workspace/lab","environment/dev"]\n')
            host_args = ["--admin", "run", "--port", str(port)]
        server = launch(
            stack,
            [args.server.resolve(), *host_args],
            env=env,
            cwd=root,
            stdout=log,
            stderr=log,
        )
        for _ in range(200):
            try:
                urlopen(endpoint + "/health/ready", timeout=0.3).close()
                break
            except OSError:
                if server.poll() is not None:
                    raise RuntimeError((root / "server.log").read_text())
                time.sleep(0.05)
        client_env = dict(os.environ, XDG_CONFIG_HOME=str(root / "config"))
        address = endpoint
        if args.tls_gateway:
            cert = root / "gateway.pem"
            gateway = launch(
                stack,
                [args.tls_gateway.resolve(), endpoint, cert],
                stdout=subprocess.PIPE,
                text=True,
            )
            address = gateway.stdout.readline().strip()
            client_env["SSL_CERT_FILE"] = str(cert)
        start = time.monotonic()
        proc = launch(
            stack,
            [args.web.resolve(), "--no-browser", "--port", "0", *(["--dev"] if args.dev else [])],
            env=client_env,
            stdout=subprocess.PIPE,
            text=True,
        )
        for line in proc.stdout:
            if line.startswith("http://127.0.0.1:"):
                entry = line.strip()
                break
        else:
            raise RuntimeError("web client exited without a private launch link")

        def metrics(phase):
            status = Path(f"/proc/{proc.pid}/status").read_text().splitlines()
            print(
                phase,
                next(line for line in status if line.startswith("VmRSS")),
                flush=True,
            )

        print(f"Listening in {(time.monotonic() - start) * 1000:.1f} ms", flush=True)
        time.sleep(2)
        metrics("Idle")
        pw = stack.enter_context(sync_playwright())
        browser = pw.chromium.launch(executable_path=args.chromium)
        stack.callback(browser.close)
        context = browser.new_context(viewport={"width": 1460, "height": 900})
        page = context.new_page()
        page.set_default_timeout(5000)
        errors = []
        page.on("pageerror", lambda e: errors.append(str(e)))
        page.on("dialog", lambda dialog: dialog.accept())
        page.goto(entry)
        page.set_viewport_size({"width": 390, "height": 844})
        page.emulate_media(color_scheme="dark")
        expect(page.locator("html")).to_have_attribute("data-theme", "dark")
        appearance = page.get_by_role("button", name="Dark appearance")

        def toggle_theme(theme):
            appearance.click()
            expect(page.locator("html")).to_have_attribute("data-theme", theme)
            expect(appearance).to_have_attribute("aria-pressed", str(theme == "dark").lower())
            icon = "sun" if theme == "dark" else "moon"
            expect(appearance.locator("svg:visible")).to_have_attribute("class", icon)

        expect(appearance).to_have_attribute("aria-pressed", "true")
        supports_reveal = page.evaluate("""() => {
            document.addEventListener("animationstart", event => {
                if (event.animationName === "theme-reveal") window.themeRevealed = true;
            });
            return !!document.startViewTransition &&
                CSS.supports("selector(:active-view-transition-type(theme))") &&
                matchMedia("(prefers-reduced-motion: no-preference)").matches;
        }""")
        toggle_theme("light")
        if supports_reveal:
            page.wait_for_function("window.themeRevealed")
        page.reload()
        expect(page.locator("html")).to_have_attribute("data-theme", "light")
        assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
        page.emulate_media(color_scheme="dark", reduced_motion="reduce")
        other = context.new_page()
        other.emulate_media(color_scheme="dark")
        other.goto(page.url)
        expect(other.locator("html")).to_have_attribute("data-theme", "light")
        toggle_theme("dark")
        assert page.evaluate("document.getAnimations().length") == 0
        expect(other.locator("html")).to_have_attribute("data-theme", "dark")
        other.close()
        page.emulate_media(color_scheme="light")
        expect(appearance).to_have_attribute("aria-pressed", "false")
        page.emulate_media(color_scheme="dark", reduced_motion="no-preference")
        expect(appearance).to_have_attribute("aria-pressed", "true")
        toggle_theme("light")
        page.set_viewport_size({"width": 1460, "height": 900})
        page.get_by_label("Display name").fill("Development workstation")
        page.get_by_label("Server address").fill(address)
        expired = secrets.token_hex(32)
        page.get_by_label("API token").fill(expired)
        page.get_by_role("button", name="Save and connect").click()
        expect(page.get_by_role("alert")).to_contain_text("authentication rejected")
        assert expired not in page.content() and expired not in page.url
        page.get_by_role("link", name="Manage connections").click()
        page.get_by_text("Edit connection", exact=True).click()
        expect(page.get_by_label("Replacement API token")).to_have_value("")
        page.get_by_label("Replacement API token").fill(api_token)
        page.get_by_role("button", name="Save changes").click()
        expect(page.get_by_role("link", name="Create workflow")).to_be_visible()
        assert api_token not in page.content() and api_token not in page.url
        page.set_viewport_size({"width": 390, "height": 844})
        expect(page.get_by_role("navigation", name="Workspace")).to_be_visible()
        assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
        page.set_viewport_size({"width": 1460, "height": 900})

        def create(id, title, template):
            page.get_by_role("link", name="Create workflow").click()
            page.get_by_label("Workflow ID").fill(id)
            page.get_by_label("Title", exact=True).fill(title)
            page.get_by_label("Template", exact=True).select_option(template)
            expect(page.get_by_label("Provider connection")).to_have_count(0)
            expect(page.get_by_label("Model identifier")).to_have_count(0)
            page.get_by_role("button", name="Create draft").click()
            expect(page.locator("#feedback")).to_contain_text("Saved draft")
            if template == "Conversational agent":
                page.locator(".drawflow-node").filter(has_text="Assistant").click()
                page.get_by_label("Provider connection", exact=True).select_option("testing")
                page.get_by_label("Model identifier", exact=True).fill("test-chat")
                page.get_by_label("Model identifier", exact=True).press("Tab")

        if args.functional:
            from functional_browser import exercise
            exercise(page, create, expect)
            assert not errors, errors
            return

        if args.tool_fixtures:
            page.get_by_role("link", name="Resources", exact=True).click()
            types = page.get_by_role("navigation", name="Resource types")
            expect(types.get_by_role("link", name="Tools", exact=True)).to_have_attribute("aria-current", "page")
            types.get_by_role("link", name="Activities", exact=True).click()
            expect(page.get_by_role("heading", name="Text input", exact=True)).to_be_visible()
            expect(page.get_by_text("Create a tool", exact=True)).to_have_count(0)
            page.reload()
            expect(types.get_by_role("link", name="Activities", exact=True)).to_have_attribute("aria-current", "page")
            page.go_back()
            expect(types.get_by_role("link", name="Tools", exact=True)).to_have_attribute("aria-current", "page")

            expect(page.get_by_text("Create a tool", exact=True)).to_have_count(0)
            resources_url = page.url

            def prepare_test(card, workspace=None, environment=None):
                expect(card.locator("select")).to_have_count(0)
                card.get_by_role("link", name="Test tool").click()
                expect(page).to_have_url(re.compile(r"/sessions\?tool="))
                if workspace:
                    page.locator('select[name="workspaceId"]').select_option(workspace)
                if environment:
                    page.locator('select[name="environmentId"]').select_option(environment)
                page.get_by_role("button", name="Create test session").click()
                expect(page.get_by_role("button", name="Run tool test")).to_be_visible()
                expect(page.locator(".turn")).to_have_count(0)
                if environment:
                    expect(page.get_by_text("Environment · " + environment, exact=True)).to_have_count(1)
                if workspace:
                    expect(page.get_by_text("Workspace · " + workspace, exact=True)).to_have_count(1)

            for tool, expected, location in [
                ("uppercase", "HELLO WORLD", {"environment": "dev"}),
                ("uppercase", "HELLO WORLD", {"workspace": "lab"}),
                ("count_words", "2", {}),
            ]:
                card = page.locator("article").filter(has=page.get_by_role("heading", name=tool, exact=True))
                prepare_test(card, **location)
                text_box=page.locator("details").filter(has=page.get_by_label("text",exact=True)).last
                if text_box.get_attribute("open") is None:text_box.locator("summary").first.click()
                page.get_by_label("text", exact=True).fill("hello world")
                page.get_by_label("text", exact=True).press("Tab")
                page.get_by_role("button", name="Run tool test").click()
                turn = page.locator(".turn").last
                expect(turn).to_contain_text(expected, timeout=15000)
                page.goto(resources_url)
            card = page.locator("article").filter(has=page.get_by_role("heading", name="calculate_statistics"))
            prepare_test(card)
            for i,value in enumerate(("2","3","10"),1):
                values=page.locator('details').filter(has=page.locator('summary').filter(has_text='values')).first
                if values.get_attribute("open") is None:values.locator('summary').first.click()
                page.get_by_role('button',name='Add item',exact=True).click()
                values=page.locator('details').filter(has=page.locator('summary').filter(has_text='values')).first
                if values.get_attribute("open") is None:values.locator('summary').first.click()
                item=page.locator('details').filter(has=page.locator('summary').filter(has_text='values '+str(i))).last
                if item.get_attribute("open") is None:item.locator('summary').first.click()
                item.get_by_label('Item',exact=True).fill(value)
                item.get_by_label('Item',exact=True).press('Tab')
            if args.screenshots:
                args.screenshots.mkdir(parents=True, exist_ok=True)
                page.screenshot(path=args.screenshots / "registered-tool.png", animations="disabled")
            page.get_by_role("button", name="Run tool test").click()
            expect(page.locator(".turn").last).to_contain_text("median", timeout=15000)
            page.get_by_role("navigation",name="Workspace").get_by_role("link", name="Workflows", exact=True).click()
            from typed_tool_browser import exercise
            exercise(page,create,expect)
            assert not errors, errors
            print("Browser typed inputs and governed test executions passed.")
            return

        create("request-review", "Request review", "Human approval")
        page.get_by_label("Editor mode",exact=True).select_option("advanced")
        expect(page.locator(".drawflow-node")).to_have_count(4)
        if args.module:
            page.get_by_role(
                "button", name="Qualification.CheckManifest", exact=True
            ).click()
            expect(page.get_by_label("maximumBytes")).to_have_attribute(
                "type", "number"
            )
            page.get_by_label("maximumBytes").fill("20")
            page.get_by_label("allowEmpty").check()
            page.get_by_role("button", name="Save draft").click()
            expect(page.locator("#feedback")).to_contain_text("Draft saved")
            print("Independent module controls passed")
            return
        page.get_by_role("button",name="Format text",exact=True).click()
        page.get_by_label("Value",exact=True).fill("Review {{input}}")
        page.get_by_label("Value",exact=True).press("Tab")
        page.locator("#inspect summary").filter(has_text="done →").click()
        page.get_by_label("Destination",exact=True).select_option(label="Confirmation")
        entry_node=page.locator(".drawflow-node").filter(has=page.get_by_text("Workflow Input",exact=True))
        format_node=page.locator(".drawflow-node").filter(has=page.get_by_text("Format text",exact=True))
        source=entry_node.locator(".output").first.bounding_box()
        target=format_node.locator(".input").first.bounding_box()
        page.mouse.move(source["x"]+source["width"]/2,source["y"]+source["height"]/2)
        page.mouse.down()
        page.mouse.move(target["x"]+target["width"]/2,target["y"]+target["height"]/2,steps=10)
        page.mouse.up()
        entry_node.click()
        expect(page.locator("#inspect summary").filter(has_text="done → Format text")).to_be_visible()
        # Hold the save request until Validate has been clicked, even on a fast host.
        pending_saves = []
        page.route("**/editor/save", lambda route: pending_saves.append(route))
        with page.expect_request("**/editor/save"):
            page.get_by_role("button", name="Save draft").click()
        page.get_by_role("button", name="Validate", exact=True).click()
        assert len(pending_saves) == 1
        pending_saves[0].continue_()
        page.unroute("**/editor/save")
        expect(page.locator("#feedback")).to_contain_text("Validated")
        # Canvas movement is presentation-only; saving again keeps revision 2.
        node = page.locator(".drawflow-node").first.bounding_box()
        page.mouse.move(node["x"] + 40, node["y"] + 20)
        page.mouse.down()
        page.mouse.move(node["x"] + 55, node["y"] + 40, steps=6)
        page.mouse.up()
        page.get_by_role("button", name="Validate", exact=True).click()
        expect(page.locator("#feedback")).to_contain_text("revision 2")
        metrics("Authoring")
        if args.screenshots:
            args.screenshots.mkdir(parents=True, exist_ok=True)
            toggle_theme("dark")
            page.screenshot(path=args.screenshots / "workflow-editor.png", animations="disabled")
            toggle_theme("light")
        page.get_by_role("button", name="Publish", exact=True).click()
        expect(page.locator("#feedback")).to_contain_text("Published")
        create_session(page, "")
        expect(page.get_by_role("button", name="Start workflow")).to_have_count(0)
        workflow_box = page.get_by_label("Run with").bounding_box()
        switch_box = page.get_by_role("button", name="Switch session").bounding_box()
        assert workflow_box["x"] + workflow_box["width"] <= switch_box["x"]
        assert abs(workflow_box["y"] - switch_box["y"]) < 4
        settings_button = page.get_by_role("button", name="Session settings")
        expect(settings_button.locator("svg")).to_be_visible()
        expect(page.get_by_role("button", name="Switch session").locator("svg")).to_be_visible()
        gear = settings_button.bounding_box()
        assert gear["y"] == switch_box["y"]
        assert 0 <= gear["x"] - switch_box["x"] - switch_box["width"] <= 16
        settings_button.click()
        settings = page.get_by_role("dialog", name="Session settings")
        expect(settings.get_by_label("Session title")).to_be_visible()
        settings.get_by_role("button", name="Close").click()
        expect(settings).to_be_hidden()
        expect(settings_button).to_be_focused()
        empty_url = page.url
        page.get_by_label("Run with").select_option("request-review")
        expect(page).to_have_url(re.compile(r"workflow=request-review$"))
        composer = page.get_by_label("Answer", exact=True)
        composer.fill("Ship")
        composer.press("Enter")
        page.get_by_role("button", name="approve", exact=True).wait_for(timeout=15000)
        expect(composer).to_be_focused()
        metrics("Monitoring")
        page.get_by_role("button", name="Switch session").click()
        drawer = page.get_by_role("dialog")
        expect(drawer.locator('[aria-current="page"]')).to_contain_text("Needs input")
        page.keyboard.press("Escape")
        expect(drawer).to_be_hidden()
        session_url = page.url
        page.get_by_role("button", name="approve", exact=True).click()
        expect(page).to_have_url(session_url)
        expect(page.locator("#snapshot")).to_contain_text("completed", timeout=15000)
        turn = page.locator(".turn").last
        status = turn.locator(".execution-status")
        details = turn.get_by_role("link", name="Execution details", exact=True)
        expect(status).to_have_attribute("title", "completed")
        expect(status.locator("svg")).to_be_visible()
        expect(details.locator("svg")).to_be_visible()
        output = turn.get_by_role("region", name="Workflow", exact=True).bounding_box()
        link = details.bounding_box()
        assert status.bounding_box()["x"] < link["x"]
        for axis, size in (("x", "width"), ("y", "height")):
            inset = output[axis] + output[size] - link[axis] - link[size]
            assert 0 <= inset <= 16
        expect(page.get_by_label("Answer", exact=True)).to_be_visible()
        expect(page.get_by_text("Answer", exact=True)).to_be_hidden()
        prompt = turn.locator(".session-prompt")
        tab = page.get_by_role("link", name="Sessions", exact=True)
        for theme in ("dark", "light"):
            toggle_theme(theme)
            underline = tab.evaluate("el => getComputedStyle(el).borderBottom")
            expect(prompt).to_have_css("border-left", underline)
            expect(page.locator(".session-input")).to_have_css("border-left-width", "4px")
        page.get_by_role("link", name="Sessions", exact=True).click()
        expect(page.locator("#snapshot")).to_have_count(0)
        expect(page.locator(".session-row").first).to_contain_text("completed")
        create_session(page, "request-review")
        page.get_by_role("button", name="Switch session").click()
        expect(drawer).to_contain_text("completed")
        drawer.get_by_role("link", name=re.compile("^Untitled session")).click()
        expect(page).to_have_url(empty_url)
        page.get_by_role("button", name="Session settings").click()
        page.get_by_role("button", name="Archive session").click()
        page.get_by_role("link", name="Show archived sessions").click()
        page.get_by_role("link", name=re.compile("^Untitled session")).click()
        expect(page).to_have_url(empty_url)
        page.get_by_role("button", name="Session settings").click()
        page.get_by_role("button", name="Restore session").click()
        expect(page.locator(".session-row").filter(has_text="completed")).to_have_count(1)
        for answer in ("Ship again", "Ship once more", "Ship one last time"):
            create_session(page, "request-review")
            page.get_by_label("Answer", exact=True).fill(answer)
            page.get_by_role("button", name="Start workflow", exact=True).click()
            page.get_by_role("button", name="approve", exact=True).click()
            expect(page.locator("#snapshot")).to_contain_text("completed", timeout=15000)

        page.get_by_role("link", name="Workflows", exact=True).click()
        workspace_nav = page.get_by_role("navigation", name="Workspace")
        expect(workspace_nav.get_by_role("link", name="Executions", exact=True)).to_have_count(0)
        workflow_card = page.locator('.workflow-card[data-workflow="request-review"]')
        expect(workflow_card.locator(".recent-executions a")).to_have_count(3)
        card_status = workflow_card.locator(".recent-executions .execution-status").first
        expect(card_status).to_have_attribute("title", "completed")
        expect(card_status.locator("svg")).to_be_visible()
        expect(card_status.locator("svg use")).to_have_attribute(
            "href", "/static/vendor/lucide-status.svg#circle-check"
        )
        expect_friendly_date(workflow_card.locator(".recent-executions time").first)
        workflow_card.get_by_role("link", name="Show more", exact=True).click()
        expect(page).to_have_url(re.compile(r"workflow=request-review"))
        expect(page.locator(".execution-list a.listrow")).to_have_count(4)
        expect(page.locator(".execution-list .execution-status").first).to_have_attribute("title", "completed")
        expect_friendly_date(page.locator(".execution-list time").first)
        page.locator(".execution-list a.listrow").first.click()
        expect(page.locator("#snapshot")).to_contain_text("completed", timeout=15000)
        expect(page.locator("#snapshot .execution-status")).to_have_attribute("title", "completed")
        expect_friendly_date(page.locator("#snapshot time").first)
        if args.without_topology:
            expect(page.locator("#snapshot")).to_contain_text(
                "does not advertise pinned topology"
            )
        else:
            expect(page.locator(".drawflow-node")).to_have_count(5)
            expect(page.locator(".activity-state").first).to_contain_text("completed")
        if args.screenshots:
            page.evaluate("window.scrollTo(0, 0)")
            page.screenshot(path=args.screenshots / "execution.png", animations="disabled")

        # Stale tabs retain their changes when the server rejects a stale revision.
        editor_url = page.url.split("/executions")[0] + "/workflows?id=request-review"
        older = page.context.new_page()
        older.goto(editor_url)
        newer = page.context.new_page()
        newer.goto(editor_url)
        newer.get_by_label("Workflow title").fill("Request review, updated")
        newer.get_by_role("button", name="Save draft").click()
        expect(newer.locator("#feedback")).to_contain_text("Draft saved")
        older.get_by_label("Workflow title").fill("Competing revision")
        older.get_by_role("button", name="Save draft").click()
        expect(older.locator("#feedback")).to_contain_text("workflow changed")
        expect(older.get_by_label("Workflow title")).to_have_value("Competing revision")
        supports_types = newer.get_by_role("button", name="Types", exact=True).count() > 0
        older.close()
        newer.close()

        def library():
            page.get_by_role("navigation",name="Workspace").get_by_role("link", name="Workflows", exact=True).click()

        def publish():
            page.get_by_role("button", name="Publish", exact=True).click()
            expect(page.locator("#feedback")).to_contain_text("Published")

        if supports_types:
            page.goto(editor_url.split("/workflows")[0] + "/resources?type=type")
            admin = page.locator("[data-type-admin]")
            admin.get_by_label("Type identifier", exact=True).fill("BrowserDecision")
            admin.get_by_label("Description", exact=True).fill("Browser qualification")
            admin.get_by_label("Property name", exact=True).fill("accepted")
            admin.get_by_role("button", name="Add property").click()
            admin.locator("summary").filter(has_text="accepted").click()
            admin.get_by_label("Property type", exact=True).select_option("boolean")
            admin.locator("summary").filter(has_text="accepted").click()
            admin.get_by_label("Required", exact=True).check()
            admin.get_by_role("button", name="Register revision").click()
            expect(admin.get_by_label("Edit revision")).to_contain_text("BrowserDecision@1")
            admin.get_by_label("Edit revision").select_option("BrowserDecision@1")
            admin.get_by_role("button", name="Inspect dependencies").click()
            expect(admin).to_contain_text("No registered dependencies")
            library()
            create("browser-counter", "Typed retry counter", "Counter iteration")
            page.locator(".drawflow-node").filter(has_text="Set variable").nth(1).click()
            expect(page.get_by_label("Operand", exact=True)).to_have_value("1")
            page.get_by_label("Operand", exact=True).fill("2")
            publish()
            create_session(page, "browser-counter")
            page.get_by_label("Answer",exact=True).fill("0")
            page.get_by_role("button", name="Start workflow").click()
            expect(page.locator(".turn").last).to_contain_text("2",timeout=15000)

            library()
            create("browser-loop", "Repeated typed counter", "Workflow Input and Return")
            page.get_by_role("button",name="Contract",exact=True).click()
            page.get_by_label("input type",exact=True).select_option("integer")
            page.locator("#inspect summary").filter(has_text="Done").click()
            page.get_by_label("Outcome type",exact=True).select_option("integer")
            entry=page.locator('.drawflow-node').filter(has_text='Workflow Input').get_attribute('data-row')
            page.get_by_role("button",name="Loop",exact=True).click()
            loop=page.locator('.drawflow-node').filter(has_text='Loop').get_attribute('data-row')
            tools=page.get_by_label('Tools and callable revisions',exact=True)
            tools.select_option(tools.locator('option').filter(has_text='workflow:browser-counter@').get_attribute('value'))
            page.get_by_label('Repeat outcome',exact=True).select_option('repeat')
            page.get_by_role('button',name='Add port: Finished',exact=True).click()
            page.locator('#inspect summary').filter(has_text='Finished →').click()
            page.get_by_label('Destination',exact=True).select_option(label='Return')
            page.locator('[data-row="'+entry+'"]').click()
            page.locator('#inspect summary').filter(has_text='done →').click()
            page.get_by_label('Destination',exact=True).select_option(label='Loop')
            page.locator('[data-row="'+loop+'"]').click()
            page.get_by_label('Workflow input mode',exact=True).select_option('reference')
            page.get_by_label('Workflow input binding',exact=True).select_option('ports.'+entry+'.done')
            page.locator('.drawflow-node').filter(has_text='Return').click()
            options=page.get_by_label('Return value binding',exact=True)
            options.select_option(options.locator('option[value^="ports.'+loop+'."]').get_attribute('value'))
            publish()
            create_session(page, 'browser-loop')
            page.get_by_label('Answer',exact=True).fill('0')
            page.get_by_role('button',name='Start workflow',exact=True).click()
            expect(page.locator('.turn').last).to_contain_text('completed',timeout=15000)
            expect(page.locator('.turn').last.locator('pre')).to_have_text('4')
            print('Native Loop body and parent authored, pinned and executed through graphical controls.')

            library()
            create("browser-boundary", "Explicit workflow boundary", "Workflow Input and Return")
            expect(page.locator(".drawflow-node")).to_have_count(2)
            page.get_by_role("button", name="Workflow Input", exact=True).click()
            expect(page.locator(".drawflow-node")).to_have_count(2)
            expect(page.get_by_role("button", name="Remove block", exact=True)).to_have_count(0)
            page.locator(".drawflow-node").filter(has_text="Return").click()
            expect(page.get_by_label("Return value mode", exact=True)).to_have_value("reference")
            page.get_by_role("button", name="Contract", exact=True).click()
            page.locator("#inspect summary").filter(has_text="Done").click()
            page.get_by_label("Outcome label", exact=True).fill("Completed value")
            page.get_by_role("button", name="Add terminal outcome", exact=True).click()
            page.locator("#inspect summary").filter(has_text="New outcome").click()
            page.get_by_label("Outcome label", exact=True).last.fill("Not found")
            expect(page.get_by_label("Outcome type", exact=True).last).to_have_value("null")
            page.locator(".drawflow-node").filter(has_text="Return").click()
            expect(page.get_by_label("Terminal outcome", exact=True)).to_have_value("done")
            expect(page.get_by_label("Terminal outcome", exact=True)).to_contain_text("Completed value")
            publish()
            create_session(page, "browser-boundary")
            page.get_by_label("Answer", exact=True).fill("Explicit boundary value")
            page.get_by_role("button", name="Start workflow", exact=True).click()
            expect(page.locator(".turn").last).to_contain_text("Explicit boundary value", timeout=15000)
            print("Explicit Input/Return authoring and execution passed.")

            library()
            create("browser-context-manager", "Explicit Context identity", "Workflow Input and Return")
            page.get_by_role("button", name="Contract", exact=True).click()
            page.get_by_label("input type", exact=True).select_option("context")
            page.locator("#inspect summary").filter(has_text="Done").click()
            page.get_by_label("Outcome type", exact=True).select_option("context")
            publish()
            library()
            create_session(page, "browser-context-manager")
            expect(page.locator('[name=typedValue]')).to_have_value('{"messages":[]}')
            page.get_by_role("button", name="Start workflow", exact=True).click()
            expect(page.locator(".turn").last).to_contain_text("completed", timeout=15000)
            expect(page.locator(".turn").last.locator("pre")).to_contain_text('"messages": []')
            library()
            create("browser-custom-context", "Explicit model Context", "Workflow Input and Return")
            for kind in ("Managed Inference", "Custom Inference", "Managed Agent", "Custom Agent", "Intelligent Dispatch"):
                expect(page.get_by_role("button", name=kind, exact=True)).to_have_count(1)
            page.get_by_role("button", name="Custom Agent", exact=True).click()
            loading = page.get_by_label("Skill loading", exact=True)
            expect(loading).to_have_value("onDemand")
            loading.select_option("alwaysInclude")
            manager=page.get_by_label("Context management workflow", exact=True)
            selected=next(value for value in manager.locator("option").evaluate_all("options => options.map(o => o.value)") if value.startswith("workflow:browser-context-manager@"))
            manager.select_option(selected)
            expect(page.get_by_label("Context replacement outcome", exact=True)).to_have_value("done")
            expect(page.get_by_label("Instructions", exact=True)).to_have_count(0)
            expect(page.get_by_label("Context management workflow", exact=True)).not_to_contain_text("browser-boundary")
            for kind in ("Managed Inference", "Custom Inference"):
                page.get_by_role("button", name=kind, exact=True).click()
                expect(loading).to_have_count(0)
            library()
            create("browser-skills", "Project guidance", "Workflow Input and Return")
            page.get_by_role("button", name="Load Text", exact=True).click()
            page.get_by_label("Text", exact=True).fill("Review the change")
            page.get_by_role("button", name="Load Skill", exact=True).click()
            page.get_by_label("Skill name", exact=True).fill("review")
            page.get_by_label("Source", exact=True).select_option("file")
            path = page.get_by_label("File path or pattern", exact=True)
            path.fill("./.agents/skills/**/SKILL.md")
            path.press("Tab")
            page.get_by_role("button", name="Save draft", exact=True).click()
            expect(page.locator("#feedback")).to_contain_text("Draft saved")
            page.reload()
            page.locator(".drawflow-node").filter(has_text="Load Skill").click()
            expect(path).to_have_value("./.agents/skills/**/SKILL.md")
            if args.screenshots:
                page.screenshot(path=args.screenshots / "load-skill.png", animations="disabled")
            page.get_by_role("button", name="Create Context", exact=True).click()
            def guidance_node(title):
                return page.locator(".drawflow-node").filter(has_text=title)

            for source, target in [("Workflow Input", "Load Text"), ("Load Text", "Load Skill"),
                                   ("Load Skill", "Create Context"), ("Create Context", "Return")]:
                guidance_node(source).click()
                page.locator("#inspect summary").filter(has_text="done →").click()
                page.get_by_label("Destination", exact=True).select_option(label=target)
            page.get_by_role("button", name="Contract", exact=True).click()
            page.locator("#inspect summary").filter(has_text="Done").click()
            page.get_by_label("Outcome type", exact=True).select_option("context")

            def bind_guidance(label, source):
                node_id = guidance_node(source).get_attribute("data-row")
                page.get_by_label(label + " binding", exact=True).select_option("ports." + node_id + ".done")

            guidance_node("Create Context").click()
            bind_guidance("Message", "Workflow Input")
            bind_guidance("Instructions", "Load Text")
            bind_guidance("Skills", "Load Skill")
            if args.screenshots:
                page.get_by_label("Message mode", exact=True).evaluate(
                    "control => control.closest('label').scrollIntoView({block:'start'})")
                page.locator("#inspect").screenshot(path=args.screenshots / "context.png", animations="disabled")
            guidance_node("Return").click()
            bind_guidance("Return value", "Create Context")
            publish()
            print("Context contracts, five AI activities and compatible management assignment inspected in Chromium.")

            library()
            create("browser-projected", "Projected callable outcomes", "Workflow Input and Return")
            page.get_by_role("button", name="Intelligent Dispatch", exact=True).click()
            page.get_by_label("Provider connection", exact=True).select_option("testing")
            page.get_by_label("Model identifier", exact=True).fill("test-chat")
            page.get_by_label("Model identifier", exact=True).press("Tab")
            page.get_by_label("Prompt mode", exact=True).select_option("literal")
            page.get_by_label("Prompt", exact=True).fill("Return this value")
            page.get_by_label("Prompt", exact=True).press("Tab")
            tools=page.get_by_label("Tools and callable revisions", exact=True)
            binding=next(value for value in tools.locator("option").evaluate_all("options => options.map(o => o.value)") if value.startswith("workflow:browser-boundary@"))
            tools.select_option([binding])
            port_labels=["browser-boundary · Completed value","browser-boundary · Not found"]
            for label in port_labels:
                page.get_by_role("button", name="Add port: "+label, exact=True).click()
            # Each application outcome has its own continuation. No implicit merge or union.
            for index,label in enumerate(port_labels):
                if index:
                    page.get_by_role("button",name="Return",exact=True).click()
                    page.get_by_label("Activity title",exact=True).fill("Return "+str(index))
                    page.get_by_label("Activity title",exact=True).press("Tab")
                else:page.locator(".drawflow-node").filter(has=page.get_by_text("Return",exact=True)).click()
                page.get_by_label("Terminal outcome",exact=True).select_option("done")
                page.get_by_label("Return value mode",exact=True).select_option("literal")
                page.get_by_label("Return value",exact=True).fill(label)
                page.get_by_label("Return value",exact=True).press("Tab")
                page.locator(".drawflow-node").filter(has=page.get_by_text("Intelligent Dispatch",exact=True)).click()
                box=page.locator("#inspect details").filter(has=page.locator("summary").filter(has_text=label+" →")).first
                if box.get_attribute("open") is None:box.locator("summary").first.click()
                box.get_by_label("Destination",exact=True).select_option(label="Return"+(" "+str(index) if index else ""))
            page.get_by_role("button",name="Return",exact=True).click()
            page.get_by_label("Activity title",exact=True).fill("Propagate")
            page.get_by_label("Activity title",exact=True).press("Tab")
            page.get_by_label("Terminal outcome",exact=True).select_option("")
            page.locator(".drawflow-node").filter(has=page.get_by_text("Intelligent Dispatch",exact=True)).click()
            page.get_by_role("button",name="Add operational continuation",exact=True).click()
            box=page.locator("#inspect details").filter(has=page.locator("summary").filter(has_text="Failure or cancellation →")).first
            if box.get_attribute("open") is None:box.locator("summary").first.click()
            box.get_by_label("Destination",exact=True).select_option(label="Propagate")
            page.locator(".drawflow-node").filter(has_text="Workflow Input").click()
            page.locator("#inspect summary").filter(has_text="done →").click()
            page.get_by_label("Destination",exact=True).select_option(label="Intelligent Dispatch")
            publish()
            print("Projected callable outcome ports authored and published through the inspector.")

            library()
            create("browser-parallel-join", "Explicit parallel questions", "Parallel questions")
            expect(page.locator(".drawflow-node")).to_have_count(6)
            page.locator(".drawflow-node").filter(has_text="Join").click()
            expect(page.locator("#inspect")).to_contain_text("Waits for every expected parallel execution path")
            publish()
            create_session(page, "browser-parallel-join")
            page.get_by_label("Answer", exact=True).fill("Start both branches")
            page.get_by_role("button", name="Start workflow", exact=True).click()
            expect(page.locator(".requests article")).to_have_count(2,timeout=15000)
            for title,answer in [("Left answer","Tests passed"),("Right answer","Review complete")]:
                question=page.locator(".requests article").filter(has=page.get_by_role("heading",name=title,exact=True))
                question.get_by_label("Answer",exact=True).fill(answer)
                question.get_by_role("button",name="Submit answer",exact=True).click()
                if title=="Left answer":expect(page.locator(".requests article")).to_have_count(1,timeout=15000)
            expect(page.locator(".turn").last).to_contain_text("Left: Tests passed; right: Review complete",timeout=15000)
            print("Explicit Parallel/Join template published and executed through both human branches.")

            library()
            create("browser-construction", "Ordered typed inputs", "Workflow Input and Return")
            page.get_by_role("button", name="Construct Array", exact=True).click()
            page.locator("#inspect summary").filter(has_text="Items").click()
            page.get_by_label("Item type",exact=True).select_option("integer")
            page.get_by_role("button",name="Add input",exact=True).click()
            page.locator("#inspect summary").filter(has_text="Input 1").click()
            page.get_by_label("Item",exact=True).fill("42")
            page.get_by_label("Item",exact=True).press("Tab")
            page.get_by_role("button",name="Add input",exact=True).click()
            array_id=page.locator(".drawflow-node").filter(has_text="Construct Array").get_attribute("data-row")
            page.get_by_role("button",name="Format text",exact=True).click()
            page.get_by_label("Value",exact=True).fill("Values: {{ports."+array_id+".done}}")
            page.get_by_label("Value",exact=True).press("Tab")
            format_id=page.locator(".drawflow-node").filter(has_text="Format text").get_attribute("data-row")
            for source,target in [("Workflow Input","Construct Array"),("Construct Array","Format text"),("Format text","Return")]:
                page.locator(".drawflow-node").filter(has_text=source).click()
                page.locator("#inspect summary").filter(has_text="done →").click()
                page.get_by_label("Destination",exact=True).select_option(label=target)
            page.locator(".drawflow-node").filter(has_text="Return").click()
            page.get_by_label("Return value binding",exact=True).select_option("ports."+format_id+".done")
            page.get_by_label("Canvas relationships",exact=True).select_option("data")
            expect(page.locator(".relationships.data .drawflow-node")).to_have_count(4)
            expect(page.locator(".relationships.data .connection")).to_have_count(1)
            expect(page.locator('[data-row="'+format_id+'"] .output')).to_have_attribute("data-port","ports."+format_id+".done")
            page.get_by_label("Canvas relationships",exact=True).select_option("execution")
            page.get_by_role("button",name="Cancel",exact=True).click()
            cancel_id=page.locator(".drawflow-node").filter(has_text="Cancel").get_attribute("data-row")
            page.get_by_label("Canvas relationships",exact=True).select_option("cancellation")
            expect(page.locator(".relationships.cancellation .drawflow-node")).to_have_count(5)
            source=page.locator('[data-row="'+cancel_id+'"] .output').bounding_box()
            target=page.locator('[data-row="'+format_id+'"] .input').bounding_box()
            page.mouse.move(source["x"]+source["width"]/2,source["y"]+source["height"]/2)
            page.mouse.down()
            page.mouse.move(target["x"]+target["width"]/2,target["y"]+target["height"]/2,steps=12)
            page.mouse.up()
            page.locator('[data-row="'+format_id+'"]').click()
            expect(page.get_by_label("Cancellation subscriptions",exact=True)).to_have_values([cancel_id])
            page.get_by_label("Cancellation subscriptions",exact=True).select_option([])
            page.get_by_label("Canvas relationships",exact=True).select_option("execution")
            page.locator('[data-row="'+cancel_id+'"]').click()
            page.locator("#inspect summary").filter(has_text="Block actions").click()
            page.get_by_role("button",name="Remove block",exact=True).click()
            publish()
            print("Data relationships and graphical cancellation subscriptions share inspector configuration.")
            create_session(page, "browser-construction")
            page.get_by_label("Answer",exact=True).fill("Construct")
            page.get_by_role("button",name="Start workflow",exact=True).click()
            expect(page.locator(".turn").last).to_contain_text("Values: [42,0]",timeout=15000)
            print("Array construction and text formatting authored and executed without JSON editing.")
            library()
            create("typed-choice-options", "Independent option values", "Workflow Input and Return")
            page.get_by_role("button", name="Choice", exact=True).click()
            choice_id = page.locator(".drawflow-node").filter(has=page.get_by_text("Choice",exact=True)).get_attribute("data-row")

            def option_box(label):
                return page.locator("#inspect details").filter(
                    has=page.locator("summary").filter(has_text=label + " →")
                ).first

            option_box("Option A").locator("summary").first.click()
            option_box("Option A").get_by_label("Option type", exact=True).select_option("integer")
            option_box("Option A").locator("summary").first.click()
            option_box("Option A").get_by_label("Option value", exact=True).fill("42")
            option_box("Option A").get_by_label("Option value", exact=True).press("Tab")
            option_box("Option A").get_by_label("Outcome name", exact=True).fill("Count")
            option_box("Option A").get_by_label("Outcome name", exact=True).press("Tab")
            option_box("Option B").locator("summary").first.click()
            option_box("Option B").get_by_label("Option type", exact=True).select_option("null")
            option_box("Option B").locator("summary").first.click()
            option_box("Option B").get_by_role("button", name="Initialise option value for selected type").click()
            page.get_by_role("button", name="Save draft", exact=True).click()
            expect(page.locator("#feedback")).to_contain_text("Draft saved")
            page.reload()
            page.locator('[data-row="'+choice_id+'"]').click()
            assert page.locator('[data-row="'+choice_id+'"]').count()==1
            option_box("Count").locator("summary").first.click()
            expect(option_box("Count").get_by_label("Option type", exact=True)).to_have_value("integer")
            expect(option_box("Count").get_by_label("Option value", exact=True)).to_have_value("42")
            option_box("Option B").locator("summary").first.click()
            expect(option_box("Option B").get_by_label("Option type", exact=True)).to_have_value("null")
            page.get_by_role("button", name="Validate", exact=True).click()
            expect(page.locator("#feedback")).not_to_contain_text("Validated")
            print("Typed Choice option controls preserve IDs and values and report incompatible terminal contracts.")

            library()
            create(
                "dynamic-editor", "Configure a model and a question", "Workflow Input and Return"
            )
            page.get_by_role("button", name="Managed Inference", exact=True).click()
            page.get_by_label("Provider connection", exact=True).select_option("testing")

            def open_settings():
                page.locator("details:not([open]) > summary").filter(
                    has_text="Dynamic inference settings"
                ).click()

            open_settings()
            page.get_by_role("button", name="Bind model", exact=True).click()
            open_settings()
            page.get_by_label("model mode", exact=True).select_option("literal")
            open_settings()
            page.get_by_label("model", exact=True).fill("test-chat")
            page.get_by_label("model", exact=True).press("Tab")
            page.get_by_label("Prompt mode", exact=True).select_option("literal")
            page.get_by_label("Prompt", exact=True).fill("Produce a proposal")
            page.get_by_label("Prompt", exact=True).press("Tab")
            inference_id=page.locator('.drawflow-node').filter(has=page.get_by_text('Managed Inference',exact=True)).get_attribute('data-row')
            def dynamic_node(title):return page.locator('.drawflow-node').filter(has=page.locator('.node-label').filter(has_text=re.compile('^'+re.escape(title)+'$')))
            def dynamic_route(label,target):
                box=page.locator('#inspect details').filter(has=page.locator('summary').filter(has_text=label+' →')).first
                if box.get_attribute('open') is None:box.locator('summary').first.click()
                box.get_by_label('Destination',exact=True).select_option(label=target)
            page.get_by_role('button',name='Confirmation',exact=True).click()
            page.get_by_label('Question mode',exact=True).select_option('template')
            page.get_by_label('Question',exact=True).fill('Approve the proposal? {{ports.'+inference_id+'.done}}')
            page.get_by_label('Question',exact=True).press('Tab')
            page.get_by_role('button',name='Merge',exact=True).click()
            dynamic_route('done','Return')
            dynamic_node('Confirmation').click()
            for outcome in ['approve','reject']:dynamic_route(outcome,'Merge')
            page.get_by_role('button',name='Return',exact=True).click()
            page.get_by_label('Activity title',exact=True).fill('Propagate')
            page.get_by_label('Activity title',exact=True).press('Tab')
            page.get_by_label('Terminal outcome',exact=True).select_option('')
            dynamic_node('Confirmation').click()
            page.get_by_role('button',name='Add operational continuation',exact=True).click()
            dynamic_route('Failure or cancellation','Propagate')
            dynamic_node('Managed Inference').click();dynamic_route('done','Confirmation')
            dynamic_node('Workflow Input').click();dynamic_route('done','Managed Inference')
            dynamic_node('Return').click()
            page.get_by_label('Return value binding',exact=True).select_option('ports.'+inference_id+'.done')
            publish()
            print('Published dynamic model configuration and a typed confirmation template in Chromium.')

        # A choice may lead to a confirmation in the same session.
        library()
        def node(title):return page.locator('.drawflow-node').filter(has=page.locator('.node-label').filter(has_text=re.compile('^'+re.escape(title)+'$')))
        def connect_outcome(label,target):
            box=page.locator('#inspect details').filter(has=page.locator('summary').filter(has_text=label+' →')).first
            if box.get_attribute("open") is None:box.locator('summary').first.click()
            box.get_by_label('Destination',exact=True).select_option(label=target)
        def object_input(property_name):
            page.get_by_role('button',name='Contract',exact=True).click()
            page.get_by_label('input type',exact=True).select_option('object')
            page.get_by_label('Property name',exact=True).fill(property_name)
            page.get_by_role('button',name='Add property',exact=True).click()
            box=page.locator('#inspect details').filter(has=page.locator('summary').filter(has_text=property_name)).last
            box.locator('summary').first.click()
            box.get_by_label('Required',exact=True).check()
        create('review-child','Review child','Workflow Input and Return')
        object_input('request')
        page.get_by_role('button',name='Text input',exact=True).click()
        question=node('Text input').get_attribute('data-row')
        page.get_by_label('Activity title',exact=True).fill('Reviewer')
        page.get_by_label('Activity title',exact=True).press('Tab')
        page.get_by_label('Question mode',exact=True).select_option('template')
        page.get_by_label('Question',exact=True).fill('Enter the review for {{input.request}}')
        page.get_by_label('Question',exact=True).press('Tab')
        node('Workflow Input').click();connect_outcome('done','Reviewer')
        node('Reviewer').click();connect_outcome('done','Return')
        node('Return').click()
        binding=page.get_by_label('Return value binding',exact=True)
        binding.select_option(label='Reviewer · done · string')
        expect(binding).to_have_value('ports.'+question+'.done')
        publish()
        if supports_types:
            library()
            create('second-review','Second review','Workflow Input and Return')
            object_input('collection')
            node('Return').click()
            page.get_by_label('Return value mode',exact=True).select_option('literal')
            page.get_by_label('Return value',exact=True).fill('Searched')
            page.get_by_label('Return value',exact=True).press('Tab')
            publish()
            library()
            create("multi-review-editor", "Multiple governed tools", "Workflow Input and Return")
            page.get_by_role("button", name="Variables", exact=True).click()
            page.get_by_label("New variable name").fill("policy")
            page.get_by_label("New variable type").select_option("string")
            page.get_by_role("button", name="Add variable", exact=True).click()
            page.locator("summary").filter(has_text="policy · run").click()
            page.get_by_label("Scope", exact=True).select_option("session")
            page.locator("summary").filter(has_text="policy · session").click()
            page.get_by_label("Initialise", exact=True).check()
            page.get_by_role("button", name="Managed Agent", exact=True).click()
            tools = page.get_by_label("Tools and callable revisions")
            keys = [tools.locator("option").filter(has_text="workflow:" + name + "@").get_attribute("value")
                    for name in ("review-child", "second-review")]
            tools.select_option(keys)
            for tool, key in [("review-child", "request"), ("second-review", "collection")]:
                title = page.locator("summary").filter(has_text=tool + " · argument ownership")
                title.click()
                page.get_by_label("Workflow supplies " + key).check()
                title.click()
                page.get_by_label(key + " binding").select_option("vars.session.policy")
            page.get_by_role("button", name="Save draft", exact=True).click()
            expect(page.locator("#feedback")).to_contain_text("Draft saved")
            page.reload()
            page.locator(".drawflow-node").filter(has_text="Managed Agent").click()
            for tool, key in [("review-child", "request"), ("second-review", "collection")]:
                page.locator("summary").filter(has_text=tool + " · argument ownership").click()
                expect(page.get_by_label(key + " binding")).to_have_value("vars.session.policy")
            library()
            create("infer-contract-editor", "Check Inference output", "Workflow Input and Return")
            page.get_by_role("button", name="Intelligent Dispatch", exact=True).click()
            page.get_by_label("Tools and callable revisions").select_option(keys[0])
            expect(page.get_by_role('button',name='Add port: review-child · Done',exact=True)).to_be_visible()
            # Independent callable results are not forced into the ordinary response contract.
            expect(page.locator('#inspect')).to_contain_text('Callable ports use the pinned revision')
        library()
        create('review-parent','Parent review','Workflow Input and Return')
        entry_id=node('Workflow Input').get_attribute('data-row')
        page.get_by_role('button',name='Call workflow',exact=True).click()
        call_id=node('Call workflow').get_attribute('data-row')
        tools=page.get_by_label('Tools and callable revisions')
        binding=tools.locator('option').filter(has_text='workflow:review-child@').get_attribute('value')
        tools.select_option(binding)
        page.get_by_role('button',name='Add port: Done',exact=True).click()
        page.get_by_role('button',name='Remove obsolete port: done',exact=True).click()
        node('Workflow Input').click();connect_outcome('done','Call workflow')
        node('Call workflow').click();connect_outcome('Done','Return')
        page.get_by_role('button',name='Return',exact=True).click()
        page.get_by_label('Activity title',exact=True).fill('Propagate')
        page.get_by_label('Activity title',exact=True).press('Tab')
        page.get_by_label('Terminal outcome',exact=True).select_option('')
        node('Call workflow').click()
        if page.get_by_role('button',name='Add operational continuation',exact=True).count():page.get_by_role('button',name='Add operational continuation',exact=True).click()
        connect_outcome('Failure or cancellation','Propagate')
        node('Call workflow').click()
        page.get_by_label('Workflow input mode',exact=True).select_option('object')
        box=page.locator('#inspect details').filter(has=page.get_by_label('request mode',exact=True)).last
        if box.get_attribute("open") is None:box.locator('summary').first.click()
        page.get_by_label('request mode',exact=True).select_option('reference')
        box=page.locator('#inspect details').filter(has=page.get_by_label('request binding',exact=True)).last
        if box.get_attribute("open") is None:box.locator('summary').first.click()
        page.get_by_label('request binding',exact=True).select_option('ports.'+entry_id+'.done')
        node('Return').click()
        value=page.get_by_label('Return value binding',exact=True)
        port=value.locator('option[value^="ports.'+call_id+'."]').first.get_attribute('value')
        value.select_option(port)
        publish()

        def start_session(workflow, prompt):
            create_session(page, workflow)
            page.get_by_label('Answer',exact=True).fill(prompt)
            page.get_by_role('button',name='Start workflow',exact=True).click()

        start_session("review-parent", "Draft")
        page.get_by_label("Answer", exact=True).wait_for(timeout=15000)
        page.get_by_role("link", name="Execution details", exact=False).click()
        panel = page.get_by_role("dialog", name="Execution details")
        panel.get_by_role("link", name="Child ·", exact=False).click()
        expect(panel.get_by_role("heading", name="review-child")).to_be_visible()
        expect(panel.get_by_label("Answer", exact=True)).to_be_visible()
        # Simulate process loss while the child is at a durable input gate.
        server.kill()
        server.wait(timeout=15)
        server = launch(
            stack, [args.server.resolve()], env=env, cwd=root, stdout=log, stderr=log
        )
        for _ in range(200):
            try:
                urlopen(endpoint + "/health/ready", timeout=0.3).close()
                break
            except OSError:
                time.sleep(0.05)
        panel.get_by_label("Answer", exact=True).fill("Approved after restart")
        session_url = page.url
        page.route("**/action/respond", lambda route: route.fulfill(status=422, body="Answer rejected"), times=1)
        panel.get_by_role("button", name="Submit answer").click()
        expect(panel.get_by_role("alert")).to_contain_text("Answer rejected")
        panel.get_by_label("Answer", exact=True).fill("Approved after restart")
        panel.get_by_role("button", name="Submit answer").click()
        expect(panel).to_contain_text("completed", timeout=15000)
        expect(page).to_have_url(session_url)
        panel.get_by_role("button", name="Close").click()
        expect(panel).to_be_hidden()
        library()
        page.locator('[data-workflow="review-parent"] .recent-executions a').first.click()
        expect(page.locator("#snapshot h2").first).to_have_text("review-parent")
        expect(page.locator("#snapshot")).to_contain_text(
            "Approved after restart", timeout=15000
        )
        library()
        create("chat-test", "Test conversation", "Conversational agent")
        page.locator(".drawflow-node").filter(has_text="Assistant").click()
        page.get_by_role("button", name="Discover models").click()
        expect(page.locator('#inspect datalist option[value="test-chat"]')).to_have_count(1)
        status = page.get_by_role("button", name="Discover models").locator(
            "xpath=following-sibling::p[1]"
        )
        expect(status).to_have_text("available · 1 model found.")
        expect(status).not_to_contain_text("test-chat")
        expect(page.locator("#inspect")).to_contain_text("Model output maximum: 2048")
        publish()
        page.get_by_role("link", name="Connections", exact=True).click()
        page.get_by_role("button", name="Open workspace").click()
        message = 'Hello "Orux"'
        Model.allow_reply.clear()
        response = page.locator(".turn").last.get_by_role("region", name="Workflow", exact=True)
        spinner = response.locator(".response-spinner")
        try:
            start_session("chat-test", message)
            expect(spinner).to_be_visible()
            expect(page.locator("#snapshot > .panelbox")).to_have_count(0)
            preview = response.locator("[data-assistant-preview]")
            expect(preview).to_have_count(1)
            expect(preview).to_be_hidden()
        finally:
            Model.allow_reply.set()
        expect(page.locator(".turn").last).to_contain_text("completed", timeout=15000)
        expect(page.locator(".markdown")).to_contain_text("Recorded reply", timeout=15000)
        expect(spinner).to_have_count(0)
        prompt_text = page.locator(".session-prompt .literal").first
        expect(prompt_text).to_have_text(message)
        for field in (prompt_text, page.locator(".markdown"), page.get_by_label("Answer", exact=True)):
            expect(field).to_have_css("font-family", re.compile("IBM Plex Mono"))
        assert page.evaluate("""async () =>
            (await document.fonts.load('14px "IBM Plex Mono"')).length > 0""")
        latest = page.get_by_role("link", name="Execution details").last
        submit = page.get_by_role("button", name="Start workflow", exact=True)
        def check_session_scroll():
            expect(latest).to_be_in_viewport()
            expect(submit).to_be_in_viewport()
            history = page.get_by_role("region", name="Session history")
            assert history.evaluate("el => el.scrollHeight > el.clientHeight")
            assert page.evaluate("document.scrollingElement.scrollHeight === innerHeight")
            expect(page.locator("html")).not_to_have_css("overflow-y", "scroll")

        check_session_scroll()
        # Grow the reply faster than the browser delivers scroll events.
        page.locator(".markdown").evaluate("""async reply => {
            for (let i = 0; i < 32; i++) {
                reply.append(document.createElement("br"));
                await new Promise(resolve => setTimeout(resolve, 8));
            }
        }""")
        expect(latest).to_be_in_viewport()
        page.set_viewport_size({"width": 390, "height": 844})
        page.reload()
        check_session_scroll()
        before = submit.bounding_box()
        answer = page.get_by_label("Answer", exact=True).bounding_box()
        assert answer["x"] + answer["width"] <= before["x"]
        assert abs(answer["y"] + answer["height"] - before["y"] - before["height"]) < 4
        prompt = page.locator(".session-prompt .literal").first.bounding_box()
        reply = page.locator(".markdown").first.bounding_box()
        assert abs(prompt["x"] - reply["x"]) < 2
        page.locator(".session-prompt").first.scroll_into_view_if_needed()
        expect(latest).not_to_be_in_viewport()
        expect(submit).to_be_in_viewport()
        assert submit.bounding_box()["y"] == before["y"]
        page.set_viewport_size({"width": 1460, "height": 900})
        draft = page.get_by_label("Answer", exact=True)
        draft.fill("Unsent message")
        session_url = page.url
        latest.click()
        expect(panel).to_be_visible()
        expect(panel.get_by_role("heading", name="chat-test")).to_be_visible()
        panel.evaluate("async el => Promise.all(el.getAnimations().map(a => a.finished))")
        bounds = panel.bounding_box()
        assert bounds["x"] > 0 and abs(bounds["x"] + bounds["width"] - page.viewport_size["width"]) < 1
        expect(page).to_have_url(session_url)
        page.keyboard.press("Escape")
        expect(panel).to_be_hidden()
        expect(draft).to_have_value("Unsent message")
        expect(latest).to_be_in_viewport()
        full_url = latest.get_attribute("href")
        latest.click()
        expect(panel.get_by_role("link", name="Open full page")).to_have_attribute("href", full_url)
        if not (args.without_topology or args.without_model_prompts):
            expect(panel).to_contain_text("Provider default")
            page.get_by_role("link", name="Inspect messages").last.click()
            expect(page.locator("#model-prompt")).to_contain_text("Hello")
            expect(page.locator("#model-prompt")).to_contain_text("Recorded reply")
            page.locator("details[data-block]").last.locator("summary").click()
            page.locator("details[data-block]").last.get_by_role("link", name="Inspect value evidence").click()
            expect(panel.locator("#value-evidence")).to_contain_text("available")
        proc.terminate()
        proc.wait(timeout=15)
        proc = launch(
            stack,
            [args.web.resolve(), "--no-browser", "--port", "0"],
            env=client_env,
            stdout=subprocess.PIPE,
            text=True,
        )
        proc.stdout.readline()
        proc.stdout.readline()
        page.goto(proc.stdout.readline().strip())
        page.get_by_role("link", name="Sessions", exact=True).click()
        if supports_types:
            expect(page.locator(".session-row")).to_have_count(10)
            page.get_by_role("link", name="Older sessions").click()
            expect(page.locator(".session-row").first).to_be_visible()
            page.get_by_role("link", name="Newer sessions").click()
        page.get_by_role("link", name=re.compile("^chat-test ")).click()
        expect(page.locator(".markdown")).to_contain_text("Recorded reply")
        # A separately installed local server can be discovered without copying tokens.
        previous = page.url
        second_port = free_port()
        local_token = secrets.token_hex(32)
        localenv = dict(
            env,
            ORUX_STATE=str(root / "second-state"),
            ORUX_WORKFLOWS=str(root / "second-workflows"),
            ORUX_PORT=str(second_port),
            ORUX_TOKEN=local_token,
        )
        launch(
            stack,
            [args.server.resolve()],
            env=localenv,
            cwd=root,
            stdout=log,
            stderr=log,
        )
        local = root / "config" / "orux"
        local.mkdir(mode=0o700)
        (local / "config.toml").write_text(
            f"schema_version=1\n[server]\nport={second_port}\n"
        )
        (local / "auth.json").write_text(json.dumps({"credentials": {"server.token": local_token}}))
        for file in local.iterdir():
            file.chmod(0o600)
        for _ in range(200):
            try:
                urlopen(
                    f"http://127.0.0.1:{second_port}/health/ready", timeout=0.3
                ).close()
                break
            except OSError:
                time.sleep(0.05)
        page.get_by_role("link", name="Connections", exact=True).click()
        page.get_by_role("button", name="Use local workstation").click()
        expect(page.locator(".server-link")).to_contain_text("Local workstation")
        page.goto(previous)
        expect(page.get_by_role("alert")).to_contain_text("server selection changed")
        expect(page.locator("body")).not_to_contain_text("Recorded reply")
        page.get_by_role("link", name="Connections", exact=True).click()
        page.locator(".item").filter(has_text="Development workstation").get_by_role(
            "button", name="Open workspace"
        ).click()
        page.goto(previous)
        expect(page.locator(".markdown")).to_contain_text("Recorded reply")
        # Queue a new request before the running execution becomes uncertain.
        Model.allow_reply.clear()
        try:
            start_session("chat-test", "Simulate rate limit")
            expect(page.locator(".response-spinner")).to_be_visible()
            expect(composer).to_be_focused()
            page.keyboard.type("Continue with this message")
            page.keyboard.press("Enter")
            expect(page.locator(".turn").last).to_contain_text("Waiting for checkout")
            expect(composer).to_be_focused()
            page.keyboard.type("Cancel this message")
            page.keyboard.press("Enter")
            expect(page.locator(".turn")).to_have_count(3)
            page.locator(".turn").last.get_by_role("link", name="Execution details").click()
            panel.get_by_role("button", name="Cancel execution").click()
            expect(panel).to_contain_text("cancelled")
            panel.get_by_role("button", name="Close").click()
            expect(page.locator(".turn").last).to_contain_text("cancelled")
        finally:
            Model.allow_reply.set()
        proceed = page.get_by_role("button", name="Continue session", exact=True)
        expect(proceed).to_be_visible(timeout=15000)
        expect(page.locator(".turn").first).to_contain_text("uncertain")
        waiting = page.locator(".turn").nth(1)
        expect(waiting).to_contain_text("Waiting for checkout")
        page.get_by_role("link", name="Review the execution").click()
        expect(panel).to_contain_text("provider_rate_limited")
        panel.get_by_role("button", name="Close").click()
        proceed.click()
        expect(waiting).to_contain_text("Recorded reply", timeout=15000)
        expect(proceed).to_have_count(0)
        page.reload()
        expect(page.locator(".turn")).to_have_count(3)
        expect(page.locator(".turn").last).to_contain_text("cancelled")
        expect(page.locator(".turn").first).to_contain_text("uncertain")
        expect(proceed).to_have_count(0)
        if not (args.without_topology or args.without_model_prompts):
            check_memory(page, "chat-test")
            page.get_by_role("button", name="Start workflow", exact=True).click()
            expect(page.locator(".turn").last).to_contain_text("completed", timeout=15000)
            page.get_by_role("link", name="Execution details").last.click()
            page.get_by_role("link", name="Inspect messages").last.click()
            prompt = page.locator("#model-prompt")
            expect(prompt).to_contain_text("Use local time for incident reports.")
            expect(prompt).not_to_contain_text("Use UTC")
            expect(prompt).not_to_contain_text("Cancel this message")
            panel.get_by_role("button", name="Close").click()
            check_brain(page)
        assert not errors, errors
        assert api_token not in page.content() and local_token not in page.content()
        print("Author, validate, publish, submit, approve and inspect passed")


if __name__ == "__main__":
    main()
