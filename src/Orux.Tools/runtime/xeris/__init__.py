"""Local computations. Use python -m xeris --help for discovery."""

import json
import os

__version__ = "1.0.0"


def runtime() -> dict:
    """Read the invocation snapshot. No credentials or workflow submission API."""
    return json.loads(os.environ["XERIS_RUNTIME"])
