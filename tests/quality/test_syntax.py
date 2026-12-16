"""Check the repository column limit."""

from pathlib import Path
import tempfile
import unittest

from scripts.quality import line_width


class SyntaxTests(unittest.TestCase):
    def test_line_width(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "Sample.cs"
            for prefix, width in [("//", 2), ("//\t", 4), ("//\f", 3)]:
                path.write_text(prefix + "x" * (100 - width))
                self.assertEqual(list(line_width(path)), [])
                path.write_text(prefix + "x" * (101 - width))
                error, = line_width(path)
                self.assertIn("ORUX001", error)
