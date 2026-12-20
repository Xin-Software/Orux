"""Show local help without accessing the workspace."""

import argparse
import json

from orux import request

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

In Python use orux.request("work", offset=0).
Brain commands use an activation-scoped local channel. Examples:
    orux work '{"offset":0}'
    orux interactions
    orux promises
    orux search '{"query":"deployment"}'
    orux document '{"id":"..."}'
    orux workflows
    orux delegate '{"workflow":"review","version":"...","key":"job1","input":{"value":"review"}}'
Use the same key and input for retries. Acceptance does not indicate completion.""",
)
parser.add_argument("method", nargs="?", choices=[
    "work", "interactions", "workflows", "delegate", "promises", "search", "document"
])
parser.add_argument("params", nargs="?", default="{}")
args = parser.parse_args()
if args.method:
    try:
        print(json.dumps(request(args.method, **json.loads(args.params))))
    except (ValueError, TypeError, OSError) as error:
        parser.exit(1, f"{error}\n")
else:
    parser.print_help()
