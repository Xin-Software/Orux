# Coding standards

- Build with warnings treated as errors.
- Keep C# source within 100 columns, counting tabs at four-column stops.
- Use an explicit local type when the initializer does not make the type apparent. Use explicit
  built-in types.
- Document public classes and methods with XML summaries. StyleCop also checks exposed members
  such as properties and constructors.
- Cover remaining values with a fallback in switch statements and expressions. Handle named enum
  members explicitly.
- Use statically checked types throughout. Avoid `dynamic`.
- When a parameter or argument list wraps, put each item and the closing delimiter on separate
  lines.
- Put `if` and `return` statements on their own lines.
- Remove unused `using` directives.

## Verification

Run `python3 scripts/lint.py --base origin/main` from the repository root with the SDK from
`global.json`, Python 3, and Node.js with npm installed. Omit `--base` to check local changes
against `HEAD`. The check includes untracked C# files and builds the solution in lint mode.
It also analyzes standalone C# projects when their source files change.

The `dynamic` ban applies across tracked C# files. Public API documentation findings are reported
throughout the projects analyzed by the check. Existing findings appear as warnings, and findings
on added or modified lines fail the check. The other style rules apply to added or modified lines.
The same check runs on pull requests and pushes to main.
