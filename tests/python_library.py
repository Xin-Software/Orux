"""Exercise typed workspace tools from the Release service output."""

import sys
import unittest
from contextlib import chdir
from pathlib import Path
from tempfile import TemporaryDirectory

runtime = Path(__file__).resolve().parents[1] / "src/Orux.Service/bin/Release/net11.0/runtime"
sys.path.insert(0, str(runtime))
from project_tools import dispatch


class Files(unittest.TestCase):
    def test_search_preserves_partial_results(self):
        with TemporaryDirectory() as directory, chdir(directory):
            Path("large").write_bytes(b"x" * ((1 << 20) + 1))
            Path("useful").write_text("hit")
            self.assertEqual(
                dispatch("workspace_search", {"query": "hit"}),
                {"matches": ["useful:1: hit"], "truncated": True},
            )

    def test_typed_create_respects_reserved_utf8_bytes(self):
        with TemporaryDirectory() as directory, chdir(directory):
            text = "λ" * 4096
            with self.assertRaises(ValueError):
                dispatch("workspace_create", {"path": "large", "text": text + "x"})
            self.assertFalse(Path("large").exists())
            dispatch("workspace_create", {"path": "ok", "text": text})
            self.assertEqual(Path("ok").read_text(), text)


if __name__ == "__main__":
    unittest.main()
