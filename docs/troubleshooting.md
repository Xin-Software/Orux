[Documentation](README.md)

# Troubleshoot Orux

## Opening Orux and connecting

| What you see | What to check |
| --- | --- |
| GitHub has no installer assets | Public installation needs a release with both installer scripts. Check [Orux Releases](https://github.com/Xin-Software/orux/releases) or use the build your administrator provides. |
| The browser did not open | In the terminal running Orux Web, copy the private launch link and paste it into the browser. Keep that terminal open. If the link has already been used, reopen the original browser or restart Orux Web for a fresh link. |
| **Use local workstation** is missing | Run server setup and check that the server and Orux Web run under the same Linux account. Restart the web application if necessary. |
| A saved server fails to open | In **Connections**, choose **Test**. For a local server, check it is running. For a remote server, check the HTTPS address, trusted certificate and runner token with the administrator. A previous **Verified** timestamp records an earlier check. |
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
| **Create workflow** is missing | Open **Connections** and select **Unlock operator access**. If authoring is still unavailable, check with the server administrator. |
| The workflow is missing from **Published workflow** | Confirm that **Publish** succeeded, then check the active server and your access. |
| A session is missing | Open the same server under the same access level and check **Show archived sessions**. Return to operator access through **Unlock operator access** or to runner access through **Open workspace**. |
| The session uses an older workflow | Select the published workflow for the next run. Existing runs keep their revision. |
| A draft will not validate | Select the error for the affected block, then check its input, outcome routes and any resources it needs. |

## Models and executions

| What you see | What to check |
| --- | --- |
| Provider missing or unavailable | Check that the server has the AI profile, the named provider is configured and permitted for your access, and the server was restarted after configuration. Ask the administrator to run `orux provider test NAME`, replacing `NAME` with the connection name. |
| Model missing from discovery | Enter the exact **Model identifier** supplied by your provider or administrator. Check the execution if that model refuses the request. |
| An execution is waiting | Check **Pending requests** in the session or open **Requests**. Some responses require operator access. |
| An execution failed | Open **Execution details**, inspect the failed activity and check any related model call, child execution or tool result. |
| An external step is interrupted or uncertain | Verify whether the action took effect before retrying. A user cancellation or lost connection can leave an external operation running. |

[Return to your sessions](operations.md) · [Configure an AI conversation](first-ai-conversation.md)
