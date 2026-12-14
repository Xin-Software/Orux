[Documentation](README.md)

# Give a workflow a tool

A **tool** performs an operation, such as calculating a result or reading an authorised file. Add a **Tool Call** activity when the workflow should always perform that operation at a specific step. Assign a tool to an agent when the model should decide whether to use it. A **skill** supplies guidance to the agent. Tool access comes from the workflow and server permissions.

For Shell and Python, see [execution environments](environments.md). Each model request shares the [execution budget](capacity.md). Orux releases confirmed unused reservations.

## Test a calculation tool

This walkthrough uses the [calculate-statistics example](../examples/tools/calculate-statistics). It calculates a mean and median using Python. You need operator access and a server administrator who can activate the tool. The server needs Python 3, Bubblewrap, prlimit and working unprivileged Linux user namespaces for this package.

1. Obtain both files in the calculation package, `tool.toml` and `calculate.py`. In Orux Web, unlock operator access and open **Resources → Tools**.
2. Open **Import an existing tool package**. Choose `tool.toml` under **Tool manifest** and `calculate.py` under **Implementation file**, then select **Register tool**. Registration checks the package and saves it on the server.
3. Ask the administrator to grant `tool/calculate_statistics` to the operator for testing and to each runner who should use it. The administrator should retain other required grants, drain work affected by the resource change and restart to activate it.
4. Find the tool in **Resources → Tools** and select **Prepare tool test**. Expand **values**, select **Add item** three times and enter `2`, `3` and `10` in the three **Item** fields. Select **Run tool test**. The session should report a mean of 5 and a median of 3. Open **Execution details** to see the tool call.

## Add the tool to a workflow

1. In your draft, add **Tool Call**, then choose the tool in the block's settings.
2. Fill its input fields or choose **Bind** to supply a value from an earlier step. Use **Input source → Workflow value** when one binding supplies the whole input object.
3. Connect the **Done** route to the next activity or to **Return**. The tool's result is available as a binding on that route.
4. Validate and test with sample values before publishing.

For an agent, select the tool on its activity under **Tools and callable revisions**. The selected model must support tool calling. Use the [callable workflow guide](workflow-invocation.md) if the operation is itself a workflow.

## Register or govern your own tools

Open **Resources → Tools → Create a tool** to write or upload a Python script or wrap an installed program. Name the tool, describe its operation and define the input fields. For Python tools, also define the result format. Use **Version, permissions and limits** to configure time limits, workspace access or operator approval. **Create tool** registers it. Activation and grants follow the same steps as for an imported package.

For a packaged tool on the server, start from the [example manifest](../examples/tools/calculate-statistics/tool.toml). In a terminal under the installation account, run these commands from the directory containing the package folder. Substitute your package directory and registered name if using a different tool.

```bash
orux tools validate ./calculate-statistics
orux tools register ./calculate-statistics
orux tools show calculate_statistics
```

Validate before registering. Identical registration is safe to repeat. Use `orux tools register PATH --replace` for a changed package or `orux tools retire NAME` to deactivate it. Drain affected work before restarting to apply a tool or grant change. A change of resource policy can affect a suspended execution.

Set `approval = true` under the manifest's permissions, or choose mandatory approval in the tool builder, to require an operator decision for the proposed operation. Use **Tool Call** directly or place it in a callable workflow assigned to an agent. Each approval applies to the recorded tool revision, arguments and workspace for one attempt. Check the outcome before retrying after an interruption.

### Package reference

- A package includes a schema-version-1 TOML manifest of up to 16 KiB and optionally one named implementation file of up to 64 KiB. Names start with a lowercase letter and use up to 48 lowercase letters, digits or underscores.
- For `json-stdio`, the process reads one UTF-8 JSON input and writes one result matching the declared output. Input has an 8 KiB limit. The [tool result policy](capacity.md) allows 64 KiB by default. Send diagnostics to standard error. Invalid responses and nonzero exits fail the tool call.
- For `command`, fix the executable and arguments in the registration. Use `stdin_field` to pass one declared input field. Results include exit code and captured output. A timeout, sandbox setup failure or stream over the limit fails the call.
- Package executions use isolated networking, a cleared environment and bounded temporary storage. Changes to an installed executable can require explicit replacement. Treat interpreter, library and executable dependencies as part of installation.
- Execution artefacts are visible to authorised readers and can include sensitive tool output. They expire after 24 hours and are subject to quotas.

## Use files from a workspace

A managed workspace gives a workflow access to a specific directory. An administrator creates it with `orux workspace create lab` and places the intended files in the directory the command prints. Keep other files and credentials outside it. Keep the directory stable while workflows are using it.

Grant `workspace/lab` and the individual tools needed to list, read or search files. Modification also requires `workspace-write/lab` and the appropriate write tool. The user selects **lab** under **Workspace** when starting the session. Child workflows need their own permitted scope. A registered package with read access receives a read-only snapshot. Use the governed file tools to make changes.

For more sample packages and workflow designs, see [tool composition examples](../examples/tool-platform/workflows/README.md).

For host settings, see [administrator permissions](administration.md#serve-remote-workstations) and the `modules.local_tools` section of `orux config reference`. Named commands with networking or workflow-supplied arguments require explicit grants and configuration on the server. [Tool API reference](api.md#registered-tools-and-workspaces).
