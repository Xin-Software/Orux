[Documentation](README.md)

# Work with sessions and requests

A **workflow** defines the steps to follow. A **session** keeps the inputs, results and previous turns for one piece of work. An **execution** is one attempt started by an input in that session. If a workflow needs your answer before it can continue, it adds a **request** to the session.

| Open | To do this |
| --- | --- |
| **Sessions** | Start work with a published workflow or reopen previous work. |
| **Requests** | Find decisions and answers that need a response. |
| **Workflows** | Open a draft or inspect recent executions. |
| **Resources** | Browse the activities, tools and other resources your server makes available. |
| **Connections** | Choose a saved server, check a connection or replace an API token. |

## Change the appearance

Select the moon for dark mode or the sun for light mode.
When you select the same mode as your device, Orux follows future device changes automatically.

![The appearance button sits beside the server name in the top right corner.](images/appearance.png)

## Create a session

1. Open **Sessions**.
2. Select **New Session**.
3. Choose an [execution environment](environments.md) if you need one. This choice applies to all runs in the session.
4. Select **Continue**.

![Step one selects the dev environment for every run in this session.](images/choose-environment.png)

5. Select a **Published workflow** or leave **Choose later** selected.
6. Select **Create session**. Orux opens the session without starting a run.

![Step two lets you select a published workflow or choose later.](images/choose-workflow.png)

## Send a message

1. Select a workflow under **Run with** at the top of the session.
2. Enter the required input at the bottom.
3. Press Enter or select the up arrow.

The text input keeps focus after you send a message. A Braille spinner indicates a pending response.

![A spinner appears in the reply while the assistant prepares its answer.](images/pending.png)

To switch workflows, change **Run with** before your next message. The environment stays the same.

![A follow-up question and answer appear above the input. Each reply has status and details icons.](images/conversation.png)

The input stays at the bottom of the window. The conversation follows new output automatically.
Scroll up to pause automatic scrolling. Scroll to the bottom to resume it.

A highlighted left border marks the input box and your previous messages.
The icons at the bottom right of each reply show the execution status and link to **Execution details**.

### Inspect Shell output

During a shell call, the reply shows the command and a preview of standard output and errors.
When the command finishes, Orux collapses the preview into one line.
Select that line to inspect the saved command, output and exit code.
For long output, open **Execution details** to find the retained output.
If the server disables or expires evidence, the session cannot show the saved command or output.

![The expanded pwd command shows the working directory and exit code.](images/shell.png)

## Reuse a note across sessions

All authenticated clients on this server can read and edit operator memory.
Keep credentials and private information out of notes.

1. Select the bookmark beside your message.
2. Edit **Memory text** to keep only the information you need.
3. Select **Save memory**.
4. Open another session with a text input.
5. Select **Operator memory** beside **Switch session**.
6. Enter a phrase in **Search memories**.
7. Select **Search**.
8. Select **Insert into message**.
9. Review the message before you send it.

![Operator memory shows the source execution and controls to edit, insert or forget a note.](images/operator-memory.png)

Orux keeps one note per execution. **Source execution** opens the original run.
**Edit** changes the saved note. **Forget** removes the note and its revisions.
The original transcript, execution records, backups and messages that already contain the text remain.
Workflows receive a note only when you include it in their input.

## Find or organise your sessions

**Sessions** shows the 10 newest sessions first. Each row shows the latest run’s workflow, start time and state.
**Needs input** means that at least one run has a pending request.
Select **Older sessions** to see earlier sessions. The server returns up to 100 sessions per archive view.

![Recent sessions lists the environment, latest workflow, time and state.](images/sessions.png)

Select the **Switch session** icon beside the gear to open the left panel. Select a session to open it.
Press Escape to close the panel.

![The left panel highlights the current session and lists the other sessions.](images/switch-session.png)

### Rename or archive a session

1. Open a session.
2. Select the gear beside **Switch session**.
3. Change **Session title**.
4. Select **Rename**.

![Session settings contains Rename and Archive session.](images/settings.png)

Select **Archive session** to remove the session from the active list.
To find it again, select **Show archived sessions** on **Sessions**.
Open the session settings. Select **Restore session**.

### Check the session resources

The gear opens **Session settings**. Check the environment and workspace here.
Create a new session if you need a different environment.

![Session settings identifies dev as the environment.](images/environment-settings.png)

Select a published workflow for each run. The run keeps that revision. Other runs can use the session while a run waits for input. Orux coordinates updates through [session checkout](environments.md#sharing-state). Draft tests keep their draft revision.

To use a separate **Workspace**, leave **Execution environment** at **None**.
Select the workspace in the first step of **New Session**.

![The wizard offers the lab workspace when no environment applies.](images/workspace.png)

### Attach a text file

Attachments use separate storage. A workspace selection alone does not enable attachments.
Start a session with a workflow that uses an attachment tool such as `read_file`.

1. Open **Session settings**.
2. Choose a file under **Text attachment**.
3. Check **Filename** and **Contents**.
4. Select **Attach**.

![The attachment form shows agenda.txt and its contents before upload.](images/attachment.png)

The workflow needs permission to read the file. See [workspace tools and permissions](tools.md#use-files-from-a-workspace).

## Answer a request

1. In your session, look under **Pending requests**. To find requests across your work, open **Requests**.
2. Read the question and choose a response or enter an answer. The request shows when it expires. Open **Requesting execution** if you need more context before responding.
3. If it has expired or someone answered it already, reopen the execution to see its current state.

![Requests shows the pending question, expiry, execution link and available responses.](images/requests.png)

## Review an execution

Select the **Execution details** icon at the bottom right of a result. A panel slides in from the right.
Select **Close** or press Escape to return to the conversation. Select **Open full page** for a separate view.

![The execution panel opens beside the conversation and shows the activity graph.](images/execution-panel.png)

1. Check the execution status and workflow revision at the top of the panel.
2. Use the activity graph and **Activity occurrences** to see which steps ran and what each step produced. Expand a visit and select **Inspect value evidence** when available to see the inputs and outputs recorded for that visit.
![An expanded Return occurrence includes the Inspect value evidence link.](images/occurrence.png)

3. For an AI step, use **Model calls** and **Inspect messages** where available to see the conversation and instructions sent to the model. An older or expired record may lack this evidence. Inputs and outputs can include sensitive material supplied to a workflow. The server can retain that material in its data and backups.

![Model calls shows the model, output limit source and Inspect messages control.](images/model-calls.png)

You can also open **Workflows**. Select a run under **Recent executions** on the workflow card.

![The workflow library lists the latest run below review-agenda.](images/library.png)

A completed execution can return a rejection such as `false`. Check the result as well as the execution state. Check external services for changes before repeating any interrupted or uncertain action.

An uncertain execution blocks later work in the session.
Select **Review the execution** to inspect what happened.
Select [**Continue session**](troubleshooting.md#continue-a-session-after-an-uncertain-execution) to let queued and future work proceed.
The original execution stays uncertain. Orux does not retry it.

![The session warning offers Review the execution and Continue session.](images/uncertain.png)

[Fix a stalled or failed execution](troubleshooting.md#models-and-executions) · [Build and edit workflows](workflows.md)
