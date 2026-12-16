[Documentation](README.md)

# Troubleshoot Orux

## Opening Orux and connecting

| What you see | What to check |
| --- | --- |
| GitHub has no installer assets | Public installation needs a release with both installer scripts. Check [Orux Releases](https://github.com/Xin-Software/orux/releases) or use the build your administrator provides. |
| The browser did not open | In the terminal running Orux Web, copy the private launch link and paste it into the browser. Keep that terminal open. If the link has already been used, reopen the original browser or restart Orux Web for a fresh link. |
| **Use local workstation** is missing | Run server setup and check that the server and Orux Web run under the same Linux account. Restart the web application if necessary. |
| A saved server fails to open | In **Connections**, choose **Test**. For a local server, check it is running. For a remote server, check the HTTPS address, trusted certificate and API token with the administrator. A previous **Verified** timestamp records an earlier check. |
| The terminal reports a port in use | An Orux server might already be running. Check its status before starting another copy. For Orux Web, stop the earlier copy or try `"$HOME/.local/bin/orux-web" --port 7333` in Terminal. Use the new launch link. |

![Connections shows saved servers, Test and the local workstation option.](images/connections.png)

For a local server installed in the default location, run the following from a terminal under the installation account. **Ready** tells you whether the configured server is responding. The second command checks the installation and configuration.

```bash
"$HOME/.local/bin/orux" status
"$HOME/.local/bin/orux" doctor
```

For a server you started with `orux run`, errors appear in its terminal. For a background service, use `"$HOME/.local/bin/orux" logs` to read recent messages. [Server lifecycle and recovery](administration.md).

## Workflows and sessions

| What you see | What to check |
| --- | --- |
| **Create workflow** is missing | Check that the selected server supports workflow authoring. |
| The workflow is missing from **Published workflow** | Confirm that **Publish** succeeded, then check the active server. |
| A session is missing | Open the same server and check **Show archived sessions**. |
| The session uses an older workflow | Select the published workflow for the next run. Existing runs keep their revision. |
| A draft will not validate | Select the error for the affected block, then check its input, outcome routes and any resources it needs. |

![Recent sessions includes the archive link and each session’s latest run.](images/sessions.png)

### Shell needs an environment

If you see `shell_requires_environment`, check the gear in the session header.
The editor’s draft test has no environment selector.
[Run the published workflow in a session with an environment](tools.md#test-a-workflow-that-requires-an-environment).

![Session settings shows dev when the session has an environment.](images/environment-settings.png)

### The workflow returns an earlier answer

1. Open the draft in **Default** mode.
2. Select **Return**.
3. Trace the dashed data route to its source.

![The last activity runs before Return, but Return reads the original workflow input.](images/divergent.png)

A separate route can be intentional. Switching modes preserves it.
To change the result, [edit the Return binding](workflows.md#check-which-value-a-workflow-returns).

## Models and executions

| What you see | What to check |
| --- | --- |
| Provider missing or unavailable | Check the AI profile, saved connection and instance grants. Reload the editor. Start a new run to use a newly added provider. Ask the administrator to run `orux provider test NAME` with the connection name. |
| Model missing from discovery | Enter the exact **Model identifier** supplied by your provider or administrator. Check the execution if that model refuses the request. |
| An execution is waiting | Check **Pending requests** in the session or open **Requests**. |
| An execution failed | Open **Execution details**, inspect the failed activity and check any related model call, child execution or tool result. |
| An external step is interrupted or uncertain | Verify whether the action took effect before retrying. A user cancellation or lost connection can leave an external operation running. |

![Execution details shows the activity states beside the conversation.](images/execution-panel.png)

If the provider rejects your key, open **Resources → Providers** on the local workstation.
Use **Replace API key** on the affected connection. For remote servers, contact the administrator.

![The provider card has a New API key field and Save API key button.](images/manage-provider.png)

[Return to your sessions](operations.md) · [Configure an AI conversation](first-ai-conversation.md)

## Continue a session after an uncertain execution

Orux blocks later work in the session when it cannot confirm an execution’s outcome.
For example, the provider might have received a request before the connection failed.

1. Open the affected session.
2. Select **Review the execution**.
3. Check whether the external service or tool made changes.
4. Cancel any queued executions that you no longer want to run.
5. Select **Continue session** when you are ready for queued work to start.

![The warning below queued work offers Review the execution and Continue session.](images/uncertain.png)

Orux releases the session without repeating the uncertain execution.
The execution and any unknown usage remain uncertain.
New executions use the last committed session data.
Continuing cannot undo changes to files or external services.
If a worker or child execution is still active, wait for it to finish first.

For provider access errors, check your API key and model permissions.
Orux marks new HTTP 401 and 403 rejections as failed.
