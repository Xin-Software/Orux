[Documentation](README.md)

# Work with sessions and requests

A **workflow** defines the steps to follow. A **session** keeps the inputs, results and previous turns for one piece of work. An **execution** is one attempt started by an input in that session. If a workflow needs your answer before it can continue, it adds a **request** to the session.

| Open | To do this |
| --- | --- |
| **Sessions** | Start work with a published workflow or reopen previous work. |
| **Requests** | Find decisions and answers that need a response. |
| **Executions** | Inspect the steps an attempt took, its result and any errors. |
| **Workflows** | Browse published workflows or open the editor. |
| **Resources** | Browse the activities, tools and other resources your server makes available. |
| **Connections** | Choose a saved server, check a connection or replace an API token. |

## Change the appearance

Select the moon for dark mode or the sun for light mode.
When you select the same mode as your device, Orux follows future device changes automatically.

## Create a session

1. Open **Sessions**.
2. Select **New Session**.
3. Choose an execution environment if you need one. This choice applies to all runs in the session.
4. Select **Continue**.
5. Select a **Published workflow** or leave **Choose later** selected.
6. Select **Create session**. Orux opens the session without starting a run.

Select a workflow from the list beside **Switch session**. Enter the input that the workflow requires.
Select the up arrow beside the input to start the workflow.

A highlighted left border marks the input box and your previous messages.
The icons at the bottom right of each reply show the execution status and link to **Execution details**.

During a shell call, the reply shows the command and a preview of standard output and errors.
When the command finishes, Orux collapses the preview into one line.
Select that line to inspect the saved command, output and exit code.
For long output, open **Execution details** to find the retained output.
If the server disables or expires evidence, the session cannot show the saved command or output.

The input stays at the bottom of the window. The session opens at the latest output and follows new output automatically.
Scroll up to pause automatic scrolling. Scroll to the bottom to resume it.
Select the gear beside **Switch session** to open **Session settings**. The dialog shows the session environment and workspace when available.

## Find or organise your sessions

**Sessions** shows the 10 newest sessions first. Each row shows the latest run’s workflow, start time and state.
**Needs input** means that at least one run has a pending request.
Select **Older sessions** to see earlier sessions. The server returns up to 100 sessions per archive view.

Select the **Switch session** icon beside the gear to open the left panel. Select a session to open it.
Press Escape to close the panel.

1. Open **Sessions** and select an item under **Recent sessions**. If the list is empty, check the server name in the top bar.
2. Open **Session settings** and use **Session title** and **Rename** to make the session easier to recognise.
3. Choose **Archive session** in the same menu to take it out of the active list. Select **Show archived sessions** to find it again. Open it and select **Restore session** to return it to the active list.

Select a published workflow for each run. The run keeps that revision. Other runs can use the session while a run waits for input. Orux coordinates updates through [session checkout](environments.md#sharing-state). Draft tests keep their draft revision.

On servers that offer a **Workspace** choice, you can select an authorised collection of files when opening a new session. A session that supports attachments offers **Text attachment** in **Session settings**. Choose a text file, check **Filename** and **Contents**, then select **Attach**. The workflow needs permission to read that material. [Workspace tools and permissions](tools.md#use-files-from-a-workspace).

Select an [execution environment](environments.md) for Shell access to a persistent home and optional project. The administrator controls access to these resources. Each model request counts against the [execution budget](capacity.md).

## Answer a request

1. In your session, look under **Pending requests**. To find requests across your work, open **Requests**.
2. Read the question and choose a response or enter an answer. The request shows when it expires. Open **Requesting execution** if you need more context before responding.
3. If it has expired or someone answered it already, reopen the execution to see its current state.

## Review an execution

Select the **Execution details** icon at the bottom right of a result. A panel slides in from the right.
Select **Close** or press Escape to return to your draft. Select **Open full page** for a separate view.

1. Check the execution status and workflow revision at the top of the panel.
2. Use the activity graph and **Activity occurrences** to see which steps ran and what each step produced. Expand a visit and select **Inspect value evidence** when available to see the inputs and outputs recorded for that visit.
3. For an AI step, use **Model calls** and **Inspect messages** where available to see the conversation and instructions sent to the model. An older or expired record may lack this evidence. Inputs and outputs can include sensitive material supplied to a workflow. The server can retain that material in its data and backups.

A completed execution can return a rejection such as `false`. Check the result as well as the execution state. Check external services for changes before repeating any interrupted or uncertain action.

An uncertain execution blocks later work in the session.
Select **Review the execution** to inspect what happened.
Select [**Continue session**](troubleshooting.md#continue-a-session-after-an-uncertain-execution) to let queued and future work proceed.
The original execution stays uncertain. Orux does not retry it.

[Fix a stalled or failed execution](troubleshooting.md#models-and-executions) · [Build and edit workflows](workflows.md)
