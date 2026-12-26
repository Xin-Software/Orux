"""Use python -m orux --help to discover local operations."""

import json
import os
from typing import Literal, TypedDict, cast

__all__ = ["Contract", "Outcome", "Runtime", "runtime", "request"]


class Outcome(TypedDict):
    """Identify a callable outcome and its JSON schema."""

    id: str
    label: str
    schema: dict[str, object]


class Contract(TypedDict):
    """Describe an assigned workflow and its JSON input schema."""

    name: str
    description: str
    input: dict[str, object]
    outcomes: list[Outcome] | None


class Runtime(TypedDict):
    """Describe the launch context. Access applies to the workspace."""

    sessionId: str
    environmentId: str
    workspace: str | None
    shared: dict[str, str]
    timeoutSeconds: int
    home: str
    platform: Literal["Linux", "Windows"]
    shell: Literal["Bash", "PowerShell"]
    workingDirectory: str
    access: Literal["none", "read", "write"]
    network: Literal["none", "outbound", "host"]
    potentiallyModified: bool
    contracts: list[Contract]


def runtime() -> Runtime:
    """Read the launch snapshot without changing the environment.

    Returns:
        A fresh dictionary from ORUX_RUNTIME. The launcher limits requests to
        60000 bytes. Treat the snapshot as advisory. It grants no authority.

    Raises:
        KeyError: The launcher supplied no snapshot.
        json.JSONDecodeError: The environment contains invalid JSON.

    >>> try:
    ...     access = runtime()["access"]
    ... except KeyError:
    ...     access = None
    """
    return cast(Runtime, json.loads(os.environ["ORUX_RUNTIME"]))


def request(method: str, **params: object) -> object:
    """Send one bounded request through the active brain command channel.

    >>> if "ORUX_SOCKET" in os.environ:
    ...     tasks = request("work", offset=0)
    """
    import socket
    import sys

    if sys.platform != "linux":
        raise OSError("The brain command channel requires Linux.")

    message = json.dumps({"method": method, "params": params}).encode()
    if len(message) > 16384:
        raise ValueError("request_limit")
    if "ORUX_SOCKET" not in os.environ:
        raise PermissionError("This command has no brain management channel.")
    with socket.socket(socket.AF_UNIX, socket.SOCK_STREAM) as client:
        client.settimeout(5)
        client.connect(os.environ["ORUX_SOCKET"])
        client.sendall(message)
        client.shutdown(socket.SHUT_WR)
        with client.makefile("rb") as stream:
            reply = json.loads(stream.read(32769))
    if "error" in reply:
        raise ValueError(reply["error"])
    return reply["result"]
