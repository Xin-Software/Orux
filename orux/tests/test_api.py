"""Verify the public interface of the installed package."""

import doctest
import inspect
import subprocess
import sys
from pathlib import Path

import pytest

import orux
from orux import filesystem


def test_discovery() -> None:
    """Expose signatures and examples for each advertised operation."""
    guide = subprocess.check_output([sys.executable, "-m", "orux", "--help"], text=True)
    for module in (orux, filesystem):
        for name in module.__all__:
            operation = getattr(module, name)
            if inspect.isfunction(operation):
                assert name in guide
                signature = inspect.signature(operation)
                assert signature.return_annotation is not inspect.Signature.empty
                for parameter in signature.parameters.values():
                    assert parameter.annotation is not inspect.Parameter.empty
                assert ">>>" in (inspect.getdoc(operation) or "")


def test_examples(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    """Run the installed examples in an empty working directory."""
    monkeypatch.chdir(tmp_path)
    monkeypatch.delenv("ORUX_RUNTIME", raising=False)
    for module in (orux, filesystem):
        failures, attempted = doctest.testmod(module)
        assert attempted and not failures


def test_runtime(monkeypatch: pytest.MonkeyPatch) -> None:
    """Return fresh snapshots and report missing or invalid contexts."""
    monkeypatch.delenv("ORUX_RUNTIME", raising=False)
    with pytest.raises(KeyError):
        orux.runtime()
    monkeypatch.setenv("ORUX_RUNTIME", "{")
    with pytest.raises(ValueError):
        orux.runtime()
    monkeypatch.setenv("ORUX_RUNTIME", '{"access":"read"}')
    orux.runtime()["access"] = "write"
    assert orux.runtime()["access"] == "read"
