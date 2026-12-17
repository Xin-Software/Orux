[Documentation](README.md)

# Get started with Orux

Build a meeting agenda review. You will submit an agenda for approval, answer the request and see which path the workflow took. The example uses sample text and makes no external calls.

## Choose how to connect

| What you want to do | Where to start |
| --- | --- |
| Run Orux on your own computer | [Install on Linux](#install-on-linux). |
| Use a server someone set up for you | [Connect to an existing server](#connect-to-an-existing-server). |
| Run a server for other people | [Administer a Linux installation](administration.md#serve-remote-workstations). |

Orux has two parts. **Orux Web** opens the workspace in your browser. The **Orux server** runs workflows and saves your work. You can run both on the same computer under your normal Linux account.

## Install on Linux

You need a Linux computer with an x64 or ARM64 processor, a browser and an internet connection for the download. The installers use Bash, curl, GNU tar, GNU core utilities and flock. Most Linux distributions provide these through their software manager. Orux installs under your account, so run the commands as your normal user.

[Download the server installer](https://github.com/Xin-Software/Orux/releases/latest/download/install.sh) and [download the web installer](https://github.com/Xin-Software/Orux/releases/latest/download/install-web.sh).
[Orux Releases](https://github.com/Xin-Software/Orux/releases/latest) includes the archives and checksums.
Developers can [build packages from source](development.md#release-archives).

The server installer offers to install missing [Linux sandbox packages](administration.md#linux-sandbox-packages).
Accept the prompt to use networked tools. Only the package manager needs administrator access.

1. Save both files to your **Downloads** folder. Open **Terminal**, paste the following and press Enter. The installers download and verify the applications and put the commands in `~/.local/bin` under your home folder. Run each line after the preceding one succeeds.

   ```bash
   bash "$HOME/Downloads/install.sh"
   bash "$HOME/Downloads/install-web.sh"
   ```

   If you saved the files elsewhere, replace `Downloads` with the folder name or use the full path to each file. To install the version from a specific release, add `--version` and that release's tag to both commands. Expect the installer for each application to report a successful installation.

2. Prepare the server and start it in the terminal. Setup creates a private API token so Orux Web can connect. You can set up AI later.

   ```bash
   "$HOME/.local/bin/orux" setup --non-interactive
   "$HOME/.local/bin/orux" run
   ```

   Leave this terminal open while you work. The server can run quietly. In a second terminal, run `"$HOME/.local/bin/orux" status` and check that **Ready** is `True`. If you want the server to keep running after the terminal closes, see [run Orux as a background service](administration.md#run-orux-as-a-background-service).

3. In the second terminal, launch the workspace.

   ```bash
   "$HOME/.local/bin/orux-web"
   ```

   Leave this terminal open too. If the browser does not open, copy the private launch link printed in this terminal and open it in your browser. Keep the link private. If the server failed to start, run `"$HOME/.local/bin/orux" doctor` in the second terminal for diagnostics.

4. In the browser, **Connections** opens on your first launch. Select **Use local workstation**. You should land on **Workflows**, with **Local workstation** in the top bar. If the button is missing, check that both applications are running under the same Linux account and that setup finished. [Fix a connection](troubleshooting.md#opening-orux-and-connecting).

![Use local workstation appears below Save and connect.](images/connections.png)

Continue to [create the review workflow](#create-the-review-workflow).

## Connect to an existing server

1. Ask the administrator for the server's HTTPS address and **API token**. This token grants full API access.
2. Open Orux Web on your Linux workstation. If you need a copy, save `install-web.sh` from [Orux Releases](https://github.com/Xin-Software/orux/releases) to **Downloads**, or use the build your administrator provides. To install from the script, open **Terminal**, run `bash "$HOME/Downloads/install-web.sh"`, then run `"$HOME/.local/bin/orux-web"`. Leave the terminal open and use the printed private link if the browser does not open.
3. Open **Connections**.
4. Enter a **Display name** under **Add a server**.
5. Enter the **Server address**.
6. Enter the **API token**.
7. Select **Save and connect**.
8. Check the server name above the workflow library.

![The active server name appears beside the appearance control above the workflow library.](images/library.png)

If the connection fails, [check the address and token](troubleshooting.md#opening-orux-and-connecting).
If your server already has published workflows, you can [start a session](operations.md#create-a-session).

## Create the review workflow

A **workflow** is a set of connected steps. This one pauses at **Confirmation** and takes the route that matches your answer.

1. Open **Workflows**.
2. Select **Create workflow** above the library.
3. Enter `review-agenda` in **Workflow ID**.
4. Enter `Review a meeting agenda` in **Title**.
5. Select **Human approval** under **Template**.

On a shared server, use a unique ID throughout this tutorial.

![The new workflow form shows the agenda ID, title and Human approval template.](images/create-workflow.png)

6. Select **Create draft**.
7. Check the two routes from **Confirmation** to the **Return** blocks.
8. Select **Validate**.
9. Wait for **Validated**.
10. Select **Publish**.
11. Confirm publication.

**Published** makes the workflow available for new runs.
If validation fails, select the message to open the affected block.

![The Default editor shows separate approval and rejection routes and the publication controls.](images/workflow-editor.png)

## Submit an agenda and decide

A **session** keeps your inputs and results together. Each submission starts an **execution**.

1. Open **Sessions**.
2. Select **New Session**.
3. Select **Continue** without an environment.
4. Select `review-agenda` under **Published workflow**.
5. Select **Create session**.

![The second step shows review-agenda as the first workflow.](images/choose-workflow.png)

6. Enter `the planning meeting agenda` in the bottom input box.
7. Press Enter or select the up arrow.
8. Find **Approve the planning meeting agenda?** under **Pending requests**.

![The session shows the agenda, the pending question and both response buttons.](images/pending-review.png)

9. Select **approve**.
10. Check for `true` and a green check mark.
11. Select the **Execution details** icon beside the check mark.

The right panel shows which **Return** ran. The other block shows **No recorded visit**.
The **reject** button returns `false` on another attempt. Both decisions complete the workflow.

![Execution details shows the completed approval route and the true result.](images/execution-panel.png)

## Return to the session later

1. Close the execution panel.
2. Select the gear beside the workflow list.
3. Enter `Planning meeting` in **Session title**.
4. Select **Rename**.

![Session settings shows the new title and Rename button.](images/settings.png)

If both applications are still running, reopen `http://127.0.0.1:7332` in the same browser. Use your chosen port if you changed it. If the applications have stopped, start the server first and launch Orux Web again.

Check the server name in the top bar. Open **Sessions** and select **Planning meeting**. Your previous decision is still there. Enter a revised agenda to run another review in the same session.

![Recent sessions includes Planning meeting and its latest review.](images/sessions.png)

Next, [create a meeting notes assistant](first-ai-conversation.md) or [learn how to edit and test a workflow](workflows.md).
