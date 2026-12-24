"""Optional checks against the reference checkout's actual REST schemas."""
import asyncio
import json
import os
import unittest
from pathlib import Path

from aiohttp.test_utils import TestClient, TestServer
from jsonschema import Draft202012Validator

from api import Orux
from server import application

SPEC = Path(os.getenv("ORUX_SPEC", Path(__file__).resolve().parents[2] / "docs/openapi.json"))


@unittest.skipUnless(SPEC.exists(), "requires the reference checkout")
class Contract(unittest.IsolatedAsyncioTestCase):
    async def test_reference(self):
        spec = json.loads(SPEC.read_text())
        async with TestClient(TestServer(application(Orux(":memory:"), "abc")),
                              headers={"Authorization":"Bearer abc"}) as client:
            async def check(schema, path, body=None):
                response = await (client.get("/v1/"+path) if body is None else client.post("/v1/"+path, json=body))
                self.assertLess(response.status, 300)
                value = await response.json()
                validator = Draft202012Validator({"components":spec["components"], "$ref":"#/components/schemas/"+schema})
                for item in value if isinstance(value, list) else [value]:
                    validator.validate(item)
                return value
            await check("Workflow","workflows")
            await check("Resource","resources")
            s = await check("Session","sessions",{"workflow":"confirm"})
            r = await check("Run","runs",dict(sessionId=s["sessionId"], input={"prompt":"Agenda"}, idempotencyKey="1"))
            async with asyncio.timeout(3):
                while not (gates := await check("Decision","interactions")):
                    await asyncio.sleep(.02)
            g = gates[0]
            await check("Decision","interactions/"+g["interactionId"]+"/respond",
                        dict(expectedRevision=g["revision"], response="approve", idempotencyKey="2"))
            await check("Session","sessions")
            await check("Run","runs")
            await check("Usage","runs/"+r["runId"]+"/usage")
