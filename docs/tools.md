[Documentation](README.md)

# Give a workflow a tool

A **tool** performs an operation, such as calculating a result or reading an authorised file. Add a **Tool Call** activity when the workflow should always perform that operation at a specific step. Assign a tool to an agent when the model should decide whether to use it. A **skill** supplies guidance to the agent. Tool access comes from the workflow and server permissions.

For Shell and Python, see [execution environments](environments.md). Each model request shares the [execution budget](capacity.md). Orux releases confirmed unused reservations.

## Choose an operation

- Invoke an assigned [callable workflow](workflow-invocation.md) to delegate work. Orux links the child to its caller.
- Select a specific tool when its contract covers the operation. A file reader needs no Shell grant.
- Use Shell only when the task requires general commands or scripts. The selected environment limits their access.

Never invoke Orux workflows through Shell, the CLI or the management API from an execution environment.
Use the agent’s callable assignment to preserve cancellation, authority and cumulative accounting.

## Test a tool

1. Connect to your server in Orux Web.
2. Open **Resources → Tools**.
3. Select an authorised workspace or environment if the tool requires one.
4. Select **Prepare tool test** for the tool.
5. Supply the tool arguments.
6. Select **Run tool test**.
7. Inspect the result in **Execution details**.

Tests use real grants and can change external resources.
The command `orux tools test shell --stdin --environment dev` accepts JSON such as `{"command":"pwd"}`.

## Add the tool to a workflow

1. In your draft, add **Tool Call**, then choose the tool in the block's settings.
2. Fill its input fields or choose **Bind** to supply a value from an earlier step. Use **Input source → Workflow value** when one binding supplies the whole input object.
3. Connect the **Done** route to the next activity or to **Return**. The tool's result is available as a binding on that route.
4. Validate and test with sample values before publishing.

For an agent, select the tool on its activity under **Tools and callable revisions**. The selected model must support tool calling. Use the [callable workflow guide](workflow-invocation.md) if the operation is itself a workflow.

## Register a specific executable

A Linux administrator can offer one operation without granting Shell.
Use a trusted system program that works inside the [selected MXC environment](environments.md#prepare-a-computational-environment).
Orux supplies no additional mounts, network access or host fallback.

1. Drain active work and stop the server.
2. Register an environment such as `dev` if necessary.
3. Save the following JSON array as `executable-tools.json` in the private server data directory.
   The default location is `~/.local/share/orux`. Respect any `XDG_DATA_HOME` or `ORUX_STATE` override.

```json
[
  {
    "name": "print_label",
    "description": "Print a literal label and a count.",
    "executable": "/usr/bin/printf",
    "arguments": ["--", "%s: %s", {"label": {"type": "string"}},
                  {"count": {"type": "integer", "minimum": 1, "maximum": 10}}]
  },
  {
    "name": "count_readme",
    "description": "Count bytes or lines in README.md.",
    "executable": "/usr/bin/wc",
    "arguments": [{"mode": {"type": "string", "enum": ["-c", "-l"]}}, "--", "README.md"],
    "approval": true
  }
]
```

4. Add `tool/print_label` and `environment/dev` to `[access].grants` in `config.toml`.
   Include the workspace grant when applicable. Grant `tool/count_readme` separately if needed.
5. Start the server and check **Resources → Tools**.
6. Test in the web client or run this command.

```sh
printf '%s' '{"label":"new files","count":3}' | orux tools test print_label --stdin --environment dev
```

Select the tool in **Tool Call** or assign it to an Agent.
Select the environment when you start the session. Include the required grants in each callable workflow.
Leave `tool/shell` unassigned for these operations.

### Definition rules

- Use unique names of 1–64 ASCII letters, digits, underscores or hyphens. Supply a description of 1–512 characters.
- Use a directly installed executable under `/usr/bin` with the execute bit for others. Orux rejects symbolic links.
- Supply up to 64 arguments. Each string supplies one fixed argument. Use `[]` for no arguments.
- Each object declares one required input and occupies one argument position. Use strings, integers or booleans.
  Orux passes each value literally. It uses decimal integers and lowercase `true` or `false`.
- Limit each input to an explicit `enum` unless it follows a fixed `--` argument.
  Values starting with `-` or `@` always require an enumeration. Orux rejects NUL characters.
  Verify that the program honours this separator in that position. Otherwise use enumerations throughout.
- Set `approval` to `true` for approval before each invocation. The default is `false`.
- The service accepts up to 64 KiB of definitions. Keep credentials out of definitions and arguments.

Review the program's own argument grammar and its use of workspace configuration, plugins and response files.
Never accept unrestricted code, command text or format strings for a narrow tool.
An argument separator cannot disable these behaviours. MXC limits the process to its environment.

Each invocation returns the Shell result structure.
Inspect `exitCode`, `stdout`, `stderr`, `durationMs`, `truncated` and the optional `artifact` reference.
A nonzero exit is a process result. Output overflow fails the operation.

To change or remove a tool, drain work, stop the server, edit the file and restart.
Review and republish affected workflows. Prepare fresh tool tests.
Orux pins the definition, executable bytes and MXC runtime revision.
Keep the executable and host dependencies stable while serving.
Orux cannot pin shared libraries, interpreters, plugins or workspace content.

## Govern executable operations

Orux uses MXC for workflow processes. Shell requires an explicit grant and an execution environment.
Set `modules.local_tools.shell_approval` to `true` to require approval for each Shell call.
An interrupted operation can leave an uncertain result. Check its record before retrying.

Orux does not accept executable uploads.
Administrators can install trusted compiled extensions.
Execution artefacts can contain sensitive output. They expire after 24 hours and have storage limits.

## Use files from a workspace

A managed workspace gives a workflow access to a specific directory. An administrator creates it with `orux workspace create lab` and places the intended files in the directory the command prints. Keep other files and credentials outside it. Keep the directory stable while workflows are using it.

Grant `workspace/lab` and the individual tools needed to list, read or search files. Modification also requires `workspace-write/lab` and the appropriate write tool. The user selects **lab** under **Workspace** when starting the session. Child workflows need their own permitted scope.

Typed workspace tools use the same contracts for managed storage and registered projects.
List returns up to 64 names. Read returns up to 64 numbered lines from a UTF-8 file.
Search returns up to 24 matching lines within 512 entries and 4 MiB of file data.
Check `truncated` before treating the result as exhaustive.
Create and patch limit the resulting file to 8 KiB.
Consumers coordinate concurrent changes. Atomic replacement cannot protect against another writer.

Session attachments use separate storage. Set `modules.local_tools.workspace` to `read` for listing and reading.
Select `read-write` only when workflows also need attachment writes.
This setting gives no process authority.

See [administrator permissions](administration.md#serve-remote-workstations) and the [tool API](api.md#registered-tools-and-workspaces).
