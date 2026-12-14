"""Show local help without accessing the workspace."""

import argparse

parser = argparse.ArgumentParser(
    prog="python -m orux",
    formatter_class=argparse.RawDescriptionHelpFormatter,
    description="""Read the launch context with orux.runtime() inside Shell.
Use orux.filesystem for relative paths under the current directory.
  list_directory, search_files    List names or find files by pattern.
  read_file, search_text          Read UTF-8 or find literal text.
  create_file, patch_file         Create or replace text atomically.

Try these commands in Python:
    from orux import filesystem as fs
    help(fs.search_text)
    print(list(fs.search_files("*.py", limit=10)))

Check each function's help for limits and examples. Catch fs.SearchIncomplete
during iteration to keep earlier matches. Coordinate concurrent writes yourself.
The operating system enforces access. Invoke workflows through assigned
callables. This library cannot submit workflows.""",
)
parser.parse_args()
parser.print_help()
