# C# coding standards

Read these rules before changing C# code. Run `python3 scripts/lint.py` from the repository root.
Use Git, Python 3.10 or later and the .NET SDK from `global.json`.
Pull requests and pushes to main run the same command.

## Mandatory checks

- Treat warnings as errors, except for the advisory measurements below.
- Keep lines within 100 columns. Tabs advance to four-column stops (`ORUX001`).
- Use explicit built-in types. Use an explicit local type when the initializer obscures the type.
- Use statically checked types. `ORUX002` rejects the dynamic type but permits unrelated names.
- Document public classes, methods and other exposed members with XML summaries.
- Handle named enum members explicitly. Switch expressions must cover other values too.
  Switch statements can ignore irrelevant values. Reject unexpected values when an operation
  needs exhaustive handling. Avoid empty defaults.
- Start each `if` and `return` on its own line. Use a new line after each condition
  and before the body of an `else` (`ORUX004`). Braces remain optional.
- When a parameter or argument list wraps, start each item on a separate line.
  Put the closing delimiter on its own line (`ORUX005`). This includes attribute arguments.
- Prefer pattern matching when it improves readability. Use `else if` chains where they read better.
- Remove unused imports.

## Analysis and measurements

The ordinary build uses the SDK profile without Sonar. Lint enables code style and XML documentation.
`.editorconfig` selects mandatory diagnostics. `lint/roslyn.globalconfig` excludes unselected defaults
from the lint and editor profile. `Directory.Packages.props` pins the analyzers.

`SonarLint.xml` sets the numerical limits. Keep inheritance shallow (S110) and dependencies
focused (S1200). Limit independent paths (S1541), cognitive complexity (S3776) and conditional
operators (S1067). Avoid nested ternaries (S3358), redundant Boolean literals (S1125)
and dead assignments (S1854).

`lint/advisory.globalconfig` selects four measurements. Only these warnings allow lint to pass.

| Rule | Review question |
| --- | --- |
| S104 | Does this file combine unrelated responsibilities? |
| S107 | Do these parameters express a coherent operation? Review injected services separately. |
| S134 | Can early exits make nested control flow easier to follow? |
| S138 | Does this method combine distinct operations? Consider SQL and registration lists separately. |

Do not split cohesive code or hide dependencies to reduce a count.
Sonar counts code lines, excluding blank lines and comments.
The installed S3776 uses the method threshold for accessor detection and the property threshold
for its message. Keep both values equal.

## Architecture

The checks use project declarations and resolved MSBuild references, including transitive references.
These reveal unwanted dependencies even before code calls them.
[ArchUnitNET](https://github.com/TNG/ArchUnitNET) and [NetArchTest](https://github.com/BenMorris/NetArchTest)
offer type-level tests. The current constraints need only project information and .NET reflection.

- Keep project references acyclic so projects can build independently in dependency order.
- Core defines contracts. Keep the host, ASP.NET, Elsa and adapters outside Core.
- The SQLite ledger implements Core contracts independently of Elsa.
  Keep database access in persistence and host integration code.
- Elsa depends on Core. Tools and AI activities use Core and Elsa contracts.
  Keep those adapters independent so hosts can compose them separately.
- Keep inference libraries in the AI module and executable. The base service must work without them.
- Preserve the public registration methods on `IOruxModule`. New required methods break existing
  extensions. Review other public additions individually. The tests do not freeze the entire API.

See [the architecture reference](docs/architecture.md) for the design.

The Roslyn rule `ORUX007` checks resolved process calls, MXC access, receipt settlement and workflow entry points.
Offline storage inspection and the interactive configuration editor can start host processes.
BrainHost.Execute may start the fixed Linux brain launcher under the designated non-root account.
MxcProvider alone can submit commands to BrainDispatch. BrainCommands can request the fixed prerequisite probe.
Another exception is `GitHubAuthentication.Read` for Shell environments that enable GitHub authentication.
It can run only `gh auth token --hostname github.com` with fixed arguments.
Only governed tool dispatch can submit process requests. Host routes admit root runs.
Native containment tests inspect the backend directly. Ledger tests and Elsa probes exercise admission and scheduling directly.
These checks cover repository C# code. Review reflection, native calls and third-party extensions separately.

## Exceptions and review

- `.editorconfig` disables IDE0011 for optional braces. CS1591 covers missing public documentation,
  including implicit interface members. SA1604 checks summaries. `stylecop.json` excludes private
  and internal elements. SA1600 overlaps CS1591. Lint always emits XML, so SA0001 adds no coverage.
- `lint/rules/SwitchDefaults.cs` suppresses IDE0010 only when Roslyn reports no missing named cases.
  This replaces the unconditional default requirement (ORUX003). ORUX006 no longer mandates patterns.
- The pinned Agent Framework marks two required settings experimental. Each assignment immediately
  restores MAAI001.
  - `src/Orux.AI.Module/ModelRequest.cs` enables local functions alongside externally handled calls
    through `EnableInvocableFunctionBypassing`.
  - `tests/qualification/HarnessReview/Program.cs` sets `DisableCompaction` to compare full histories.

- The pinned OpenAI SDK marks its Responses interface experimental. Restore OPENAI001 immediately
  after client creation in `InferenceProviders.cs` and after each of the two SDK operations in
  `StatelessResponses.cs` that disable storage and inspect the response.

Lint restores centrally pinned packages and checks formatting across solution and standalone projects.
It requires exact direct pins and one resolved version per package across all projects.
It rebuilds one combined graph in separate output directories. It checks compiler inputs against
tracked and non-ignored untracked sources. It rejects local overrides and suppression markers.
The SDK builds the lint tool before loading its analyzers into the other projects.
Regression tests compile temporary fixtures, including changed thresholds, to detect ignored settings.

Obtain explicit approval for any suppression or weaker check. Document its location and rationale.
Repository scripts cannot protect themselves from edits. Configure [GitHub code owners](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/about-code-owners)
for shared settings, lint code, quality tests and workflows. Require independent owner review
and the lint check on the protected branch. Restrict bypass permissions.
