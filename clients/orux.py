#!/usr/bin/env python3
"""JSON-RPC command-line client. Install websocket-client==1.9.0."""
import argparse
import json
import os
import time
import sys

import websocket


from checkpoints import checkpoint
from connections import open_service
from orux_transport import request


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("method", help="RPC method, follow, checkpoint/save or checkpoint/check")
    parser.add_argument("params", nargs="?", default="{}", help="JSON object or - to read from standard input")
    parser.add_argument("--url", default=f"ws://127.0.0.1:{os.environ.get('ORUX_PORT', '7331')}/v1/ws")
    args = parser.parse_args()
    params = json.load(sys.stdin) if args.params == "-" else json.loads(args.params)
    token = os.environ.get("ORUX_TOKEN")
    while True:
        try:
            ws = open_service(args.url, token, timeout=15)
            try:
                if args.method in ("checkpoint/save", "checkpoint/check"):
                    print(json.dumps(checkpoint(ws, args.method, params), indent=2))
                    return
                if args.method != "follow":
                    print(json.dumps(request(ws, args.method, params), indent=2))
                    return
                execution_id = params["executionId"]
                request(ws, "execution/subscribe", {"executionId": execution_id})
                terminal = ("completed", "cancelled", "uncertain", "failed", "interrupted")
                # Query after subscription: changes racing with the query are harmless
                # invalidations. Reconnection always reconciles authoritative state.
                while True:
                    state = request(ws, "execution/detail", {"executionId": execution_id})
                    print(json.dumps(state), flush=True)
                    print(json.dumps(request(ws, "interaction/list", {"runId": execution_id})), flush=True)
                    if state["status"] in terminal:
                        return
                    while True:
                        frame = ws.recv()
                        if not frame:
                            raise websocket.WebSocketConnectionClosedException("Server closed the connection")
                        reply = json.loads(frame)
                        if (reply.get("method") == "execution/changed"
                                and reply["params"]["executionId"] == execution_id):
                            break
            finally:
                ws.close()
        except ValueError as error:
            parser.exit(1, f"{error}\n")
        except websocket.WebSocketBadStatusException as error:
            if error.status_code in (401, 403):
                parser.exit(1, f"Access denied (HTTP {error.status_code}). Check the token and port for the running instance.\n")
            if args.method != "follow" or error.status_code not in (502, 503, 504):
                raise
            time.sleep(1)
        except (OSError, websocket.WebSocketException):
            if args.method != "follow": raise
            time.sleep(1)


if __name__ == "__main__":
    main()
