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

## Models and executions

| What you see | What to check |
| --- | --- |
| Provider missing or unavailable | Check the AI profile, saved connection and instance grants. Reload the editor. Start a new run to use a newly added provider. Ask the administrator to run `orux provider test NAME` with the connection name. |
| Model missing from discovery | Enter the exact **Model identifier** supplied by your provider or administrator. Check the execution if that model refuses the request. |
| An execution is waiting | Check **Pending requests** in the session or open **Requests**. |
| An execution failed | Open **Execution details**, inspect the failed activity and check any related model call, child execution or tool result. |
| An external step is interrupted or uncertain | Verify whether the action took effect before retrying. A user cancellation or lost connection can leave an external operation running. |

[Return to your sessions](operations.md) · [Configure an AI conversation](first-ai-conversation.md)

## Unblock a session after a provider rejects access

Orux marks new provider authentication rejections (HTTP 401 or 403) as failed.
Earlier versions could mark these executions as uncertain and block later work.

1. Check the provider credentials and model permissions.
2. Open the affected session.
3. Review any queued executions. Cancel any that you no longer want to run.
4. Select **Unblock session**.

Orux marks the rejected execution as failed without repeating it. Queued executions can start immediately.
Orux offers this action only for a confirmed rejection with one model attempt and no tool or child calls.
For other uncertain outcomes, verify external effects before repeating any work.
