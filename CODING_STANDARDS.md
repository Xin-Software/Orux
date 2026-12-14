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

## Analyzer scope and exceptions

The SDK checks ordinary builds. The lint build adds the rules selected in `.editorconfig`
and `SonarLint.xml`. The lint and editor profile in `lint/roslyn.globalconfig` keeps unselected
analyzer defaults out of this profile. Both builds treat warnings as errors.

- In `.editorconfig`, `IDE0011` stays off because braces are optional. `ORUX004` checks line breaks.
- `CS1591` covers public documentation, including implicit public interface members.
  `SA1604` checks summaries. `stylecop.json` excludes private and internal elements.
  The profile excludes the overlapping `SA1600` check and other StyleCop defaults.
  The lint build always generates XML documentation, so it does not need `SA0001`.
- The pinned Agent Framework marks two required options as experimental.
  Each assignment locally suppresses `MAAI001` and immediately restores it.
  - `src/Orux.AI.Module/ModelRequest.cs` sets `EnableInvocableFunctionBypassing` so local
    functions can run alongside externally handled calls.
  - `tests/qualification/HarnessReview/Program.cs` sets `DisableCompaction` to preserve the full
    session history for the comparison.

## Verification

Run `python3 scripts/lint.py` from the repository root. Use the SDK from `global.json`,
Python 3, and Node.js with npm. The command checks all tracked and non-ignored untracked C#
files. It restores locked packages, checks formatting, and rebuilds the solution and standalone
projects in lint mode. Any violation fails the check, including violations on unchanged lines.
Pull requests and pushes to main run the same command.
