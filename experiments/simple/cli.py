"""Invoke an Orux RPC method with JSON parameters or a dash for stdin."""
import asyncio
import json
import os
import sys

import aiohttp


async def main(method, params="{}"):
    data = json.loads(sys.stdin.read() if params == "-" else params)
    headers = {"Authorization":"Bearer "+os.environ["ORUX_TOKEN"]}
    async with aiohttp.ClientSession(headers=headers) as client:
        async with client.ws_connect(f"ws://127.0.0.1:{os.getenv('ORUX_PORT','7431')}/v1/ws") as ws:
            for index, name in enumerate(["initialize", method]):
                await ws.send_json(dict(jsonrpc="2.0", id=index, method=name, params=data if index else {}))
                response = await ws.receive_json()
                if "error" in response:
                    raise SystemExit(response["error"]["message"])
            print(json.dumps(response["result"], indent=2))


if __name__ == "__main__":
    asyncio.run(main(*sys.argv[1:]))
