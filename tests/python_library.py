"""Unit checks for the packaged local library. Run with python3 tests/python_library.py."""

import os
import sys
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory

sys.path.insert(
    0, str(Path(__file__).resolve().parents[1] / "src/Orux.Tools/runtime")
)
from xeris import filesystem as files


class Files(unittest.TestCase):
    def test_operations(self):
        with TemporaryDirectory() as directory:
            previous = Path.cwd()
            self.addCleanup(os.chdir, previous)
            os.chdir(directory)
            try:
                files.create_file("a.txt", "aaa\r\nλ")
                with self.assertRaises(FileExistsError):
                    files.create_file("a.txt", "overwrite")
                with self.assertRaises(ValueError):
                    files.patch_file("a.txt", "aa", "b")
                files.patch_file("a.txt", "λ", "β")
                self.assertEqual(files.read_file("a.txt"), "aaa\r\nβ")
                Path("link").symlink_to("a.txt")
                with self.assertRaises(ValueError):
                    files.read_file("link")
                # An ext4 mount root commonly includes a private lost+found.
                Path("lost+found").mkdir(mode=0)
                self.assertEqual(list(files.search_files("*.txt")), ["a.txt"])
                self.assertEqual(list(files.search_text("β")), ["a.txt:2: β"])
                with self.assertRaises(ValueError):
                    files.read_file("a.txt", 2)
                with self.assertRaises(ValueError):
                    files.create_file("../unavailable", "")
            finally:
                os.chdir(previous)


if __name__ == "__main__":
    unittest.main()
