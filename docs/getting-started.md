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

**Download availability.** Public installers are pending. Check [Orux Releases](https://github.com/Xin-Software/orux/releases) for a release containing both `install.sh` and `install-web.sh`. If the assets are unavailable, you need an administrator-provided build or an existing workstation with Orux Web. Developers can [build packages from source](development.md#release-archives).

1. When the assets are available, save both installers from the latest release to your **Downloads** folder. Open **Terminal**, paste the following and press Enter. The installers download and verify the applications and put the commands in `~/.local/bin` under your home folder. Run each line after the preceding one succeeds.

   ```bash
   bash "$HOME/Downloads/install.sh"
   bash "$HOME/Downloads/install-web.sh"
   ```

   If you saved the files elsewhere, replace `Downloads` with the folder name or use the full path to each file. To install the version from a specific release, add `--version` and that release's tag to both commands. Expect the installer for each application to report a successful installation.

2. Prepare the server and start it in the terminal. Setup creates private local access credentials so Orux Web can connect. You can set up AI later.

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

4. In the browser, **Connections** opens on your first launch. Select **Use local workstation**. You should land on **Workflows**, with **Local workstation · runner** in the top bar. If the button is missing, check that both applications are running under the same Linux account and that setup finished. [Fix a connection](troubleshooting.md#opening-orux-and-connecting).

Continue to [create the review workflow](#create-the-review-workflow).

## Connect to an existing server

1. Ask the administrator for the server's HTTPS address and a **runner token**, which is the access credential for running workflows. If you want to create or edit workflows, ask for **operator access** as well.
2. Open Orux Web on your Linux workstation. If you need a copy, save `install-web.sh` from [Orux Releases](https://github.com/Xin-Software/orux/releases) to **Downloads**, or use the build your administrator provides. To install from the script, open **Terminal**, run `bash "$HOME/Downloads/install-web.sh"`, then run `"$HOME/.local/bin/orux-web"`. Leave the terminal open and use the printed private link if the browser does not open.
3. Open **Connections**. Under **Add a server**, enter a **Display name** you will recognise, the **Server address** and your **Runner token**. Select **Save and connect**. Check that the server's name appears at the top and that **Workflows** lists its published workflows.
4. If you have runner access only, open **Sessions**, select a **Published workflow** and choose **New session**. Use the fields and start button shown for that workflow. [Working with sessions and requests](operations.md).
5. If you have operator access, you can [create the review workflow](#create-the-review-workflow). If the connection fails, verify the address and token with the administrator. [Fix a connection](troubleshooting.md#opening-orux-and-connecting).

## Create the review workflow

A **workflow** is a set of connected steps. This one pauses at **Confirmation** and takes the route that matches your answer. **Operator access** lets you build workflows and make decisions that require approval.

1. In **Connections**, select **Unlock operator access**. Enter your operator token if asked. Orux takes you to the workflow library and shows **operator** next to the server name.
2. Select **Create workflow**. Enter `review-agenda` as the **Workflow ID** and `Review a meeting agenda` as the **Title**. On a shared server, choose a unique ID if someone already used this one and use that ID in the following steps.
3. Select **Human approval** under **Template**, then **Create draft**. The editor opens with **Workflow Input**, **Confirmation** and two **Return** blocks. The lines from **Confirmation** show what happens after approval or rejection.
4. Select **Validate** and wait for **Validated**. If you see an error, select the message for the affected block to open its settings. Select **Publish** and confirm. **Published** means the workflow is available for new sessions.

## Submit an agenda and decide

A **session** keeps your inputs and results together. Each time you submit an input, Orux starts an **execution**, which records what happened on that attempt.

1. Stay in the operator workspace for this tutorial. The approval needs operator access. Open **Sessions**. Select `review-agenda` under **Published workflow**, then **New session**. The list uses the workflow ID. If it is missing, check that you published it on the same server and that you still have operator access.
2. Enter `the planning meeting agenda` in **Answer** and select **Start workflow**. The session shows **Approve the planning meeting agenda?** under **Pending requests**. You can also find the decision under **Requests**.
3. Select **approve**. The session shows `true` and **completed**. Choosing **reject** on another attempt returns `false`. Both choices finish the review.
4. Select **Execution details** beside the completed result. Follow the highlighted activity states to see that one **Return** ran and the other route was unused.

![A review session waiting for the user to approve or reject the planning meeting agenda](images/pending-review.png)

## Return to the session later

In **Sessions**, open `review-agenda` from **Active sessions**. To give it a recognisable name, open **Session settings**, enter `Planning meeting` in **Session title** and select **Rename**.

If both applications are still running, reopen `http://127.0.0.1:7332` in the same browser. Use your chosen port if you changed it. If the applications have stopped, start the server first and launch Orux Web again.

Check that the top bar shows **operator** for the same server. Unlock operator access again if needed. Open **Sessions** and select **Planning meeting**. Your previous decision is still there. Enter a revised agenda to run another review in the same session.

Next, [create a meeting notes assistant](first-ai-conversation.md) or [learn how to edit and test a workflow](workflows.md).
