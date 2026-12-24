"""Loopback-only operator service."""
import asyncio
import contextlib
import fcntl
import json
import os
import secrets
from pathlib import Path

from aiohttp import web
from jsonschema.exceptions import SchemaError, ValidationError

from api import Orux

ERRORS = (ValueError, TypeError, KeyError, IndexError, AttributeError, SchemaError, ValidationError)


SERVICE = web.AppKey("service", Orux)
TOKEN = web.AppKey("token", str)


def changed(app, key):
    r = app[SERVICE].get("run", key)
    return dict(executionId=key, revision=r["revision"], status=r["state"])


async def events(request):
    key = request.match_info["id"]
    data = changed(request.app, key)
    response = web.StreamResponse(headers={"Content-Type": "text/event-stream"})
    await response.prepare(request)
    previous = None
    while request.transport and not request.transport.is_closing():
        if data != previous:
            await response.write(f"event: records\ndata: {json.dumps(data)}\n\n".encode())
            previous = data
        await asyncio.sleep(.2)
        data = changed(request.app, key)
    return response


async def socket(request):
    if "Origin" in request.headers:
        raise web.HTTPForbidden()
    ws = web.WebSocketResponse(max_msg_size=1048576)
    await ws.prepare(request)
    ready = False
    watched = {}
    while not ws.closed:
        try:
            msg = await ws.receive(timeout=.2 if watched else 300)
        except TimeoutError:
            if not watched:
                break
        else:
            if msg.type != web.WSMsgType.TEXT:
                break
            reply = {"jsonrpc": "2.0", "id": None}
            try:
                req = json.loads(msg.data)
                reply["id"] = req["id"]
                method, params = req["method"], req.get("params", {})
                if req["jsonrpc"] != "2.0" or not ready and method != "initialize":
                    raise ValueError("initialize first")
                if method == "execution/subscribe":
                    key = params["executionId"]
                    changed(request.app, key)
                    if len(watched) >= 4 and key not in watched:
                        raise ValueError("subscription limit")
                    watched[key] = None
                    result = True
                elif method == "execution/unsubscribe":
                    result = watched.pop(params["executionId"], None) is not None
                else:
                    result = request.app[SERVICE].call(method, params)
                ready = True
                reply["result"] = result
            except ERRORS as exc:
                reply["error"] = dict(code=-32602, message=str(exc)[:512])
            await ws.send_json(reply)
        for key, previous in watched.items():
            state = changed(request.app, key)
            if state != previous:
                await ws.send_json(dict(jsonrpc="2.0", method="execution/changed", params=state))
                watched[key] = state
    return ws


@web.middleware
async def auth(request, handler):
    if request.path not in ("/", "/health/live", "/health/ready"):
        if not secrets.compare_digest(request.headers.get("Authorization", "").encode(),
                                      ("Bearer "+request.app[TOKEN]).encode()):
            raise web.HTTPUnauthorized()
    try:
        return await handler(request)
    except ERRORS as exc:
        status = 404 if isinstance(exc, KeyError) else 409 if "conflict" in str(exc) else 400
        return web.json_response({"error": str(exc)[:512]}, status=status)


def endpoint(method, field=None):
    async def handle(request):
        params = await request.json() if request.can_read_body else dict(request.query)
        if field:
            params[field] = request.match_info["id"]
        if "occurrence" in request.match_info:
            params["occurrenceId"] = request.match_info["occurrence"]
        name = method or request.match_info["method"]
        result = request.app[SERVICE].call(name, params)
        if request.path.startswith("/v1/"):
            # The v1 REST schemas omit two fields used by the browser and RPC.
            if name == "session/list":
                for session in result:
                    session.pop("latestRun", None)
            if name.startswith("interaction/"):
                for gate in result if isinstance(result, list) else [result]:
                    gate.pop("sessionId", None)
                    if "response" in gate and not isinstance(gate["response"], str):
                        gate["response"] = json.dumps(gate["response"])
        return web.json_response(result, status=202 if name == "run/submit" else 200)
    return handle


async def index(request):
    return web.FileResponse(Path(__file__).with_name("index.html"), headers={
        "Content-Security-Policy": "default-src 'none'; connect-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'"})


async def health(request):
    return web.json_response({"status":"ok"})


async def worker(app):
    async def loop():
        while True:
            busy = await app[SERVICE].tick()
            await asyncio.sleep(0 if busy else .1)
    task = asyncio.create_task(loop())
    yield
    task.cancel()
    with contextlib.suppress(asyncio.CancelledError):
        await task
    app[SERVICE].db.close()


def application(service, token):
    app = web.Application(middlewares=[auth])
    app[SERVICE], app[TOKEN] = service, token
    app.cleanup_ctx.append(worker)
    app.router.add_get("/", index)
    app.router.add_get("/health/{check:live|ready}", health)
    app.router.add_get("/v1/ws", socket)
    app.router.add_get("/v1/executions/{id}/changes", events)
    app.router.add_post("/rpc/{method:.+}", endpoint(None))
    app.router.add_post("/v1/workflows/manage/{method}", manage)
    for name in ("workflow", "session", "run", "interaction", "resource", "execution"):
        app.router.add_get("/v1/"+name+"s", endpoint(name+"/list"))
    for path, method in {"capabilities":"initialize", "history":"execution/history",
                         "runs/{id}/usage":"usage/get", "runs/{id}/metrics":"execution/metrics",
                         "runs/{id}/annotations":"execution/annotations", "executions/{id}":"execution/detail",
                         "executions/{id}/occurrences/{occurrence}":"execution/occurrence",
                         "runs/{id}":"run/get", "sessions/{id}":"session/get",
                         "interactions/{id}":"interaction/get",
                         **{"executions/{id}/"+k:"execution/"+k for k in ("models","tools","occurrences","children")}}.items():
        field = path.split("s/")[0]+"Id" if "{id}" in path else None
        app.router.add_get("/v1/"+path, endpoint(method, field))
    for path, method in {"sessions":"session/start", "runs":"run/submit", "runs/{id}/cancel":"run/cancel",
                         "runs/{id}/annotations":"execution/annotate", "interactions/{id}/respond":"interaction/respond"}.items():
        app.router.add_post("/v1/"+path, endpoint(method, path.split("s/")[0]+"Id" if "{id}" in path else None))
    return app


async def manage(request):
    return await endpoint("workflow/manage/"+request.match_info["method"])(request)


if __name__ == "__main__":
    os.umask(0o077)
    path = os.getenv("ORUX_DB", "simple.sqlite")
    with open(path+".lock", "a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        token = os.environ.get("ORUX_TOKEN") or secrets.token_urlsafe(32)
        if not os.getenv("ORUX_TOKEN"):
            print("Local operator token", token, flush=True)
        web.run_app(application(Orux(path), token), host="127.0.0.1", port=int(os.getenv("ORUX_PORT", 7431)))
