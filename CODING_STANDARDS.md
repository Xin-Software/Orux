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
- Use pattern matching when a conditional would need two or more `else if` branches.
- Remove unused `using` directives.

## SonarAnalyzer rules

SonarAnalyzer runs during C# lint. The rule settings are in `.editorconfig` and
`SonarLint.xml`.

| Rule | Requirement |
| --- | --- |
| `S110` | Limit classes to five ancestors. |
| `S1200` | Limit a class to 30 type dependencies. |
| `S1541` | Keep cyclomatic complexity at or below 15. |
| `S3776` | Keep method cognitive complexity at or below 15. |
| `S1067` | Use at most three conditional operators in an expression. |
| `S3358` | Use a separate statement or pattern matching for nested ternaries. |
| `S1125` | Remove redundant Boolean literals. |
| `S1854` | Remove assignments whose values are never used. |

## Verification

Run `python3 scripts/lint.py --base origin/main` from the repository root with the SDK from
`global.json`, Python 3, and Node.js with npm installed. Omit `--base` to check local changes
against `HEAD`. The check includes untracked C# files and builds the solution in lint mode.
It also analyzes standalone C# projects when their source files change.

The `dynamic` ban applies across tracked C# files. The check reports Sonar and public API documentation
findings throughout the projects it analyzes. Existing findings appear as warnings, and findings
on added or modified lines fail the check. The other style rules apply to added or modified lines.
The same check runs on pull requests and pushes to main.
