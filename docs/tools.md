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

Tests use real grants and can change external resources.
This example runs `pwd` in a Linux environment. The command reports the working directory.

1. Open **Resources → Tools**.
2. Find **shell**.
3. Select **Test tool** on its card.

![The tool catalogue shows a Test tool link on each card.](images/tools.png)

4. Select an **Execution environment** for this test.
5. Select **Create test session**.

![The Shell test uses dev for this session.](images/tool-session.png)

6. Expand **command**.
7. Enter `pwd`.
8. Select **Run tool test**.

![The test session shows pwd in the command field above Run tool test.](images/tool-input.png)

9. Expand the command in the result.
10. Check the output and exit code.

![The expanded command shows the directory and exit code zero.](images/shell.png)

The tool stays the same across environments. Each session supplies its own environment.
The command `orux tools test shell --stdin --environment dev` accepts JSON such as `{"command":"pwd"}`.

## Add the tool to a workflow

### Let an agent choose when to call a tool

1. Open the workflow draft.
2. Select the agent on the canvas.
3. Select the tool under **Tools and callable revisions**.
4. Validate the draft.
5. For Shell, follow the [environment test procedure](#test-a-workflow-that-requires-an-environment).

![The agent has shell selected under Tools and callable revisions.](images/agent-tools.png)

The model must support tool calling. Shell also requires an [execution environment](environments.md#add-an-environment-in-the-web-client).
If **shell** is missing, check the server's tool grants.
Registering an environment leaves tool grants unchanged.
See [Reuse a workflow](workflow-invocation.md) to assign a workflow revision.

### Run a tool at a specific step

1. Set **Editor mode** to **Advanced**.
2. Add **Tool Call** from **Activities**.
3. Select **shell** under **Tool**.
4. Set **Tool arguments mode** to `object`.
5. Expand **command**.
6. Select `literal` under **command mode**.
7. Expand **command** again if necessary.
8. Enter `pwd`.

![The Shell arguments contain one literal command.](images/tool-call.png)

9. Connect the preceding activity to **Tool Call**.
10. Connect **Done** to the next activity.
11. Bind the required result fields in that activity.
12. Validate the draft.
13. Follow the environment test procedure below.

To supply a complete argument object from an earlier step, use `reference` under **Tool arguments mode**.
Check the [data route](workflows.md#check-which-value-a-workflow-returns) separately in Advanced mode.

### Test a workflow that requires an environment

The editor’s **Test** action creates a draft session without an environment.
Orux rejects a Shell execution in that session, even if the agent never calls Shell.

1. [Test the tool](#test-a-tool) in the intended environment.
2. Validate the workflow.
3. Publish the workflow on a test server.
4. Open **Sessions → New Session**.
5. Select the environment in step one.
6. Select **Continue**.
7. Choose the published workflow.
8. Select **Create session**.
9. Submit a sample input.
10. Check the result in **Execution details**.

![The first step of New Session sets dev as the execution environment.](images/choose-environment.png)

## Register a specific executable

A Linux administrator can offer one operation without granting Shell.
Install a trusted executable on the server. This example uses `/opt/statistics/bin/calculate`.
The program accepts `-- DATASET` and writes one JSON object such as `{"mean":4.5,"median":4}`.

1. Drain active work. Resolve uncertain operations. Stop the server.
2. Prepare a private home as described in [execution environments](environments.md).
3. Expose the installed program directory to the environment.

```sh
orux environment register dev /srv/agent-home --programs=/opt/statistics
```

Use `environment update` for an existing environment. Repeat all applicable workspace and option arguments.
Each `--programs=/absolute/path` gives **every process in that environment** read-only access to the directory.
Include only trusted code and dependencies. Keep secrets outside these directories.
Keep program directories separate from workspaces and private homes.
Use real directory roots. Executable links must resolve to the same target inside MXC.
Expose any required additional directories explicitly. Orux leaves the search path unchanged.

4. Save one definition as `statistics.json`.

```json
{
  "name": "calculate_statistics",
  "description": "Calculate statistics for a dataset.",
  "executable": "/opt/statistics/bin/calculate",
  "arguments": ["--", {"dataset": {"type": "string"}}],
  "output": {
    "type": "object",
    "properties": {"mean": {"type": "number"}, "median": {"type": "number"}},
    "required": ["mean", "median"],
    "additionalProperties": false
  }
}
```

5. Check the contract and register the tool. Neither command runs the program.

```sh
orux tools validate statistics.json
orux tools register statistics.json
orux tools list
orux tools inspect calculate_statistics
```

6. Add `tool/calculate_statistics` and `environment/dev` to `[access].grants` in `config.toml`.
   Include any required workspace grant. Leave `tool/shell` unassigned.
7. Start the server. Check **Resources → Tools**. Test with an installed dataset.

```sh
printf '%s' '{"dataset":"sample"}' | orux tools test calculate_statistics --stdin --environment dev
```

8. Select the tool in **Tool Call**. Bind the next activity to `mean` on the **Done** route.
   Alternatively, assign the tool to an Agent. Include the grants in each callable workflow.
   Select `dev` when you start the session.

### Definition rules

- Use unique names of 1–64 ASCII letters, digits, underscores or hyphens. Supply a description of 1–512 characters.
- Supply an absolute path to a regular file that the service account can read and execute.
  MXC must expose the target read-only. System programs such as `/usr/bin/wc` usually need no extra directory.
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

### Results and revisions

Omit `output` to receive the Shell result structure.
Inspect `exitCode`, `stdout`, `stderr`, `durationMs`, `truncated` and the optional `artifact` reference.
A nonzero exit is a process result. Output overflow fails the operation.

Supply an inline Orux value schema in `output` to receive a typed result.
The program must exit with code zero and write one UTF-8 JSON value to standard output.
Send diagnostics to standard error. Each stream has a 32 KiB limit. Normal value limits also apply.
Orux validates the complete output. A nonzero exit, invalid JSON or schema mismatch fails the tool call.
The execution record retains the confirmed exit code. Orux does not retry the operation.

For changes, drain work and stop the server.
Registering the same definition again leaves the file unchanged.
Use `orux tools register statistics.json --replace` to change a definition.
Use `orux tools retire calculate_statistics` to remove it. Remove obsolete grants.
Restart the server.
Review and republish affected workflows. Prepare fresh tool tests.
Orux pins the definition, resolved target, executable bytes and MXC runtime revision.
Validation checks the host file. Test each environment to verify access and dependencies.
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

![The session wizard offers lab as a separate workspace when the environment is None.](images/workspace.png)

Typed workspace tools use the same contracts for managed storage and registered projects.
List returns up to 64 names. Read returns up to 64 numbered lines from a UTF-8 file.
Search returns up to 24 matching lines within 512 entries and 4 MiB of file data.
Check `truncated` before treating the result as exhaustive.
Create and patch limit the resulting file to 8 KiB.
Consumers coordinate concurrent changes. Atomic replacement cannot protect against another writer.

[Session attachments](operations.md#attach-a-text-file) use separate storage. Set `modules.local_tools.workspace` to `read` for listing and reading.
Select `read-write` only when workflows also need attachment writes.
This setting gives no process authority.

See [administrator permissions](administration.md#serve-remote-workstations) and the [tool API](api.md#registered-tools-and-workspaces).
