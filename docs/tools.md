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

1. Unlock operator access in Orux Web.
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

## Govern executable operations

Orux uses MXC for workflow processes. Shell requires an explicit grant and an execution environment.
Set `modules.local_tools.shell_approval` to `true` to require operator approval for each Shell call.
An interrupted operation can leave an uncertain result. Check its record before retrying.

Orux does not accept executable uploads or command manifests.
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
