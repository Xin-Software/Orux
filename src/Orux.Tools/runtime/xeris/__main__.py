import argparse

parser = argparse.ArgumentParser(
    description="""Import xeris.filesystem for list_directory, read_file,
create_file, patch_file, search_files and search_text. Use help(function) for details.
Example: from xeris.filesystem import search_files; print(list(search_files('*.py')))
Use xeris.runtime() for the current session, environment, workspace, access,
potentiallyModified and assigned callable contracts. Callables run through the agent only."""
)
parser.parse_args()
parser.print_help()
