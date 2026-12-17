"""Use python -m orux --help to discover local operations."""

import json
import os
from typing import Literal, TypedDict, cast

__all__ = ["Contract", "Outcome", "Runtime", "runtime"]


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
    network: Literal["none", "outbound"]
    potentiallyModified: bool
    contracts: list[Contract]


def runtime() -> Runtime:
    """Read the launch snapshot without changing the environment.

    Returns:
        A fresh dictionary from ORUX_RUNTIME. The launcher limits requests to
        60000 bytes. Treat the snapshot as advisory. It grants no authority.
        Invoke assigned workflows through the agent only.

    Raises:
        KeyError: The launcher supplied no snapshot.
        json.JSONDecodeError: The environment contains invalid JSON.

    >>> try:
    ...     access = runtime()["access"]
    ... except KeyError:
    ...     access = None
    """
    return cast(Runtime, json.loads(os.environ["ORUX_RUNTIME"]))
