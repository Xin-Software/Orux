"""Local chat provider for disposable Orux installations."""
from contextlib import contextmanager
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
from threading import Thread


@contextmanager
def installed_model():
    with ThreadingHTTPServer(("127.0.0.1", 0), ToolModel) as model:
        worker = Thread(target=model.serve_forever, daemon=True)
        worker.start()
        try:
            yield model
        finally:
            model.shutdown()
            worker.join()


def provider_config(model):
    return (
        '\n[providers.simulator]\ntype="ollama"\n'
        f'base_url="http://127.0.0.1:{model.server_port}"\n'
    )


class ToolModel(BaseHTTPRequestHandler):
    """Exercise installed provider configuration without a live model."""

    def log_message(self, *args):
        pass

    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        last = body["messages"][-1]
        if last["role"] == "tool" or not body.get("tools"):
            message = dict(role="assistant", content=last["content"])
            finish_reason = "stop"
        else:
            arguments = json.loads(last["content"])
            tools = [item["function"] for item in body["tools"]]
            tool = next(item for item in tools if "arguments" in item["parameters"]["properties"]) \
                if "arguments" in arguments else tools[0]
            call = dict(id="invoke", type="function", function=dict(
                name=tool["name"], arguments=json.dumps(arguments)))
            message = dict(role="assistant", tool_calls=[call])
            finish_reason = "tool_calls"
        response = json.dumps(dict(
            id="chatcmpl-qualification", object="chat.completion", created=1, model=body["model"],
            choices=[dict(index=0, message=message, finish_reason=finish_reason)],
            usage=dict(prompt_tokens=24, completion_tokens=12, total_tokens=36)
        )).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(response)))
        self.end_headers()
        self.wfile.write(response)
