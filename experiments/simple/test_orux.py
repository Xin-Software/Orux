import json
import tempfile
import unittest

from aiohttp.test_utils import TestClient, TestServer
from server import application
from api import Orux


class Scripted(Orux):
    async def request(self, body):
        self.requests.append(json.loads(json.dumps(body)))
        value = self.answers.pop(0)
        output = value if isinstance(value, list) else [dict(type="message", content=[dict(type="output_text", text=value)])]
        return dict(usage=dict(input_tokens=20, output_tokens=3), output=output)


class Tests(unittest.IsolatedAsyncioTestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.path = folder.name+"/test.db"
        self.start()

    def start(self):
        self.app = Scripted(self.path)
        self.app.requests = []
        self.app.answers = []
        self.call = self.app.call
        self.addCleanup(self.app.db.close)

    async def drain(self):
        for _ in range(100):
            if not await self.app.tick() and not self.app.next_run():
                return
        self.fail("did not settle")

    async def test_restart(self):
        p = dict(workflow="confirm", input={"prompt":"Agenda"}, idempotencyKey="1")
        r = self.call("run/submit", p)
        self.assertEqual(r, self.call("run/submit", p))
        with self.assertRaises(ValueError):
            self.call("run/submit", dict(p, workflow="echo"))
        await self.drain()
        self.app.db.close()
        self.start()
        w = self.call("workflow/manage/get", {"id":"confirm"})
        self.call("workflow/manage/unpublish", w)
        g, = self.call("interaction/list", {})
        answer = dict(interactionId=g["interactionId"], expectedRevision=1, idempotencyKey="2", response="approve")
        with self.assertRaises(ValueError):
            self.call("interaction/respond", dict(answer, expectedRevision=0))
        self.assertEqual(self.call("interaction/respond", answer), self.call("interaction/respond", answer))
        await self.drain()
        self.assertEqual(self.call("run/get", r)["result"], "Agenda")

    async def test_brain(self):
        self.call("brain/setup", dict(identity="A", instructions="Help", model="test", discovery=True))
        self.app.answers = [[dict(type="function_call", name="remember", call_id="c", arguments='{"text":"Blue"}')],
                            "OK", "Blue is preferred", "Colour", '{"disposition":"handled","reply":"Blue"}', "SKIP"]
        for i, message in enumerate(("Prefer Blue", "What colour?")):
            p = dict(conversationId="thread", eventId=str(i), text=message)
            r = self.call("brain/send", p)
            self.assertEqual(r, self.call("brain/send", p))
            await self.drain()
            run = self.call("run/get", r)
            self.assertEqual(run["state"], "completed", run)
        self.assertEqual(run["result"], "Blue")
        self.assertIn("Prefer Blue", self.app.requests[3]["input"][0]["content"])
        self.assertEqual(len(self.call("document/search", {"query":"blue"})), 2)
        self.assertEqual(self.call("brain/budget", {})["spent"], 138)
        self.assertFalse(self.app.answers)

    async def test_http(self):
        async with TestClient(TestServer(application(self.app,"abc"))) as client:
            self.assertEqual((await client.get("/v1/runs")).status,401)
            headers = {"Authorization":"Bearer abc"}
            response = await client.post("/v1/runs", headers=headers,
                json=dict(workflow="echo", input={"value":42}, idempotencyKey="a"))
            self.assertEqual(response.status,202)
            key = (await response.json())["runId"]
            async with client.ws_connect("/v1/ws", headers=headers) as ws:
                for m in ("initialize", "execution/subscribe"):
                    await ws.send_json(dict(jsonrpc="2.0", method=m, params={"executionId":key}, id=1))
                    self.assertIn("result", await ws.receive_json())
                while (await ws.receive_json(timeout=2))["params"]["status"] != "completed":
                    pass
            response = await client.get("/v1/runs/"+key, headers=headers)
            self.assertEqual((await response.json())["result"],42)

    def publish(self, design):
        p = dict(id=design["id"], revision=0, published=None, design=design)
        w = self.call("workflow/manage/save", p)
        self.assertEqual(self.call("workflow/manage/check", w), [])
        result = self.call("workflow/manage/publish", w)
        with self.assertRaises(ValueError):
            self.call("workflow/manage/publish", w)
        return result

    async def test_child(self):
        from engine import example
        d = example("parent", "Call workflow")
        d["rows"][1].update(workflow="confirm", version=self.call("workflow/manage/get", {"id":"confirm"})["published"])
        self.publish(d)
        r = self.call("run/submit", dict(workflow="parent", input={"prompt":"First"}, idempotencyKey="p"))
        await self.drain()
        gate, = self.call("interaction/list", {"runId":r["runId"]})
        self.call("interaction/respond", dict(interactionId=gate["interactionId"], expectedRevision=1,
                                               response="approve", idempotencyKey="a"))
        await self.drain()
        self.assertEqual(self.call("run/get", r)["result"], "First")

    async def test_host(self):
        from engine import example
        from unittest.mock import patch
        import os
        if not os.geteuid():
            self.skipTest("Host requires an unprivileged account")
        self.publish(example("command", "Shell"))
        with patch.dict(os.environ, ORUX_HOST_DIR=tempfile.gettempdir()):
            for profile in ("host", "none"):
                session = self.call("session/start", dict(workflow="command", environmentId=profile))
                r = self.call("run/submit", dict(sessionId=session["sessionId"], input={"prompt":"printf ready"},
                                                 idempotencyKey=profile))
                await self.drain()
                result = self.call("run/get", r)
                if profile == "host":
                    self.assertEqual(result["result"], {"exitCode":0, "output":"ready"})
                else:
                    self.assertEqual(result["state"], "failed")

    async def test_uncertain(self):
        self.call("brain/setup", dict(identity="A", instructions="Help", model="test"))
        r = self.call("brain/send", dict(conversationId="thread", eventId="x", text="hello"))
        with self.app.db:
            while not self.app.step(self.app.next_run()):
                pass
        self.app.db.close()
        self.start()
        self.assertEqual(self.call("run/get", r)["state"], "uncertain")
        self.assertFalse(self.call("brain/status", {})["enabled"])
        self.call("brain/restore", dict(target="current"))
        self.app.answers = ["recovered"]
        new = self.call("brain/send", dict(conversationId="thread", eventId="y", text="ok"))
        await self.drain()
        self.assertEqual(self.call("run/get", new)["result"], "recovered")
        self.assertEqual(len(self.app.requests),1)

    async def test_beliefs(self):
        self.call("brain/setup", dict(identity="A", instructions="Help", model="test"))
        for i in range(3):
            self.app.answers.append("ok")
            self.call("brain/send", dict(conversationId=str(i), eventId=str(i), text="build"))
            await self.drain()
            if i:
                self.app.answers.append(json.dumps(dict(belief="version "+str(i), opposed=[])))
                item = self.call("brain/consolidate", dict(topic="build", events=["0",str(i)]))
                await self.drain()
                self.call("brain/review-belief", dict(topic="build", id=item["id"], decision="approve"))
        beliefs = self.call("brain/beliefs", dict(topic="build"))
        self.assertEqual([b["state"] for b in beliefs], ["approved","superseded"])

    async def test_docs(self):
        p = dict(name="orux.discovery", version=1, expectedRevision=0, payload={"finding":"old"})
        old = self.call("document/save", p)
        new = self.call("document/save", dict(p, links=[dict(kind="supersedes",id=old["id"])],
                                                 payload={"finding":"current"}))
        self.assertEqual(self.call("document/search", dict(query="finding")), [new])
        with self.assertRaises(ValueError):
            self.call("document/save", dict(p,id=new["id"]))
        self.assertEqual(self.call("document/read", dict(id=old["id"], revision=1)), old)

    async def test_queue(self):
        s = self.call("session/start", dict(workflow="confirm"))
        r = self.call("run/submit", dict(sessionId=s["sessionId"], idempotencyKey="1", input={"prompt":"x"}))
        second = self.call("run/submit", dict(sessionId=s["sessionId"], workflow="echo",
                                            idempotencyKey="2", input={"prompt":"y"}))
        await self.drain()
        self.assertEqual(self.call("run/get",second)["state"],"queued")
        self.call("run/cancel",r)
        await self.drain()
        self.assertEqual(self.call("run/get",second)["result"],"y")
        self.assertEqual(self.call("interaction/list",{})[0]["state"],"cancelled")

    async def test_http_approval(self):
        async with TestClient(TestServer(application(self.app,"abc")), headers={"Authorization":"Bearer abc"}) as client:
            self.assertEqual((await client.get("/")).status, 200)
            w = await (await client.post("/rpc/workflow/manage/get",json={"id":"confirm"})).json()
            self.assertEqual(w["id"], "confirm")
            session = await (await client.post("/v1/sessions",json={"workflow":"confirm"})).json()
            r = await (await client.post("/v1/runs",json=dict(sessionId=session["sessionId"],
                            input={"prompt":"Agenda"},idempotencyKey="abc"))).json()
            key = r["runId"]
            async with client.get(f"/v1/executions/{key}/changes") as stream:
                import asyncio
                async with asyncio.timeout(3):
                    while b'"waiting"' not in await stream.content.readuntil(b"\n\n"):
                        pass
            g, = await (await client.get("/v1/interactions")).json()
            res = await client.post("/v1/interactions/"+g["interactionId"]+"/respond",
                json=dict(expectedRevision=g["revision"], response="reject",idempotencyKey="d"))
            self.assertEqual(res.status, 200)
            async with asyncio.timeout(3):
                while True:
                    run = await (await client.get("/v1/runs/"+key)).json()
                    if run["state"] == "completed":
                        break
                    await asyncio.sleep(.02)
            self.assertEqual(run["outcome"], "rejected")

    async def test_provider(self):
        from aiohttp import web
        from unittest.mock import patch
        import os

        provider = web.Application()
        async def respond(req):
            body = await req.json()
            self.assertEqual(req.headers["Authorization"], "Bearer dummy")
            self.assertEqual(body["model"], "test")
            return web.json_response(dict(output=[dict(type="message",content=[dict(type="output_text",text="yes")])],
                                          usage=dict(input_tokens=17,output_tokens=1)))
        provider.router.add_post("/v1/responses", respond)
        async with TestServer(provider) as stub:
            service = Orux(":memory:")
            self.addCleanup(service.db.close)
            with patch.dict(os.environ, OPENAI_API_KEY="dummy", ORUX_MODEL="test",
                            ORUX_RESPONSES_URL=str(stub.make_url("/v1/responses"))):
                run = service.call("run/submit",dict(workflow="inference",input={"prompt":"ready?"},idempotencyKey="q"))
                while await service.tick():
                    pass
                self.assertEqual(service.call("run/get",run)["result"],"yes")
                self.assertEqual(service.budget()["spent"],18)
