[Documentation](README.md)

# Reuse a workflow

Use **Call workflow** to run an existing set of steps from another workflow. The workflow that calls it is the **parent**. The called workflow runs as a **child execution** and returns a result to the parent.

The parent releases its worker slot while it waits for the child. The child has separate requests and execution records. [Configure child sessions and resource grants](environments.md#delegating-work).

## Delegate a workflow

Use **Delegate workflow** when the caller can continue after Orux accepts the work.
Select a published callable revision.
Bind its typed input.
The **Done** output contains a JSON receipt as text.
The receipt gives the execution ID, session ID, parent IDs, target version and correlation ID.
Orux uses the delegated execution ID for correlation.
A retry with the same submission key and input returns the original execution.

Each delegation starts a new session by default.
Enable **Named session** to reuse a session under the parent session.
The caller must have a session for this option.
Orux queues work behind the current session holder.
Use the same environment and directory settings on subsequent requests.
Select **Inherit environment** to request the parent environment.
Orux checks resource grants before admission.
All calls and delegations share the initiating run’s inference, tool, activity and invocation limits.

![The Delegate workflow assignment uses the named agenda-review session.](images/delegate-workflow.png)

For **Managed Agent** or **Custom Agent**, enable **Independent child session** on a callable assignment.
Select **Delegate workflow and return receipt**.
The model receives the acceptance receipt as a tool result.
Existing assignments continue to wait for a result.

![The Managed Agent assignment enables an independent child session and returns a delegation receipt.](images/agent-delegation.png)

### Monitor delegated work

Use two execution slots for concurrent progress.
One worker then excludes delegated execution trees.
With one slot, a suspended approval releases the worker.
An active operation can delay the next decision.

The brain subscribes the initiating operator conversation automatically.
Only operator messages can start delegations from the brain.
Internal notifications cannot start another delegation.
Use `brain/subscribe` to add another operator conversation.
Give a Beax bridge the `brain/reconcile` scope for one delegated run ID.
The bridge can repeat `brain/reconcile` after each notification.
This scope cannot add recipients or approve work.
Orux reads the current ledger and deduplicates each event per conversation.
The inbox retains pending delivery across restarts without a bridge.

Use `brain/subscriptions` to find execution IDs.
Inspect `run/get` and `interaction/list` for current evidence.
Only the operator can answer human approvals through `interaction/respond`.
Cancelling the caller leaves accepted work running.
Cancel the delegated execution separately with `run/cancel`.
Check the final state before you retry an action.
An uncertain result requires independent verification.

## Reuse the agenda review

You need the published [agenda review](getting-started.md#create-the-review-workflow). It accepts an agenda description and returns an approval value of `true` or `false`.

If you chose another ID, replace `review-agenda` with that ID throughout this guide.

### Define the parent result

Open **Workflows**.

1. Select **Create workflow**.
2. Enter `agenda-check` in **Workflow ID**.
3. Enter `Agenda check` in **Title**.
4. Select **Workflow Input and Return** under **Template**.
5. Select **Create draft**.
6. Set **Editor mode** to **Advanced** to assign both bindings manually.
7. Open **Contract**.
8. Expand **Done**.
9. Select `boolean` under **Outcome type**.

![The parent contract sets the Done outcome type to boolean.](images/contract.png)

### Select the child revision

10. Add **Call workflow** from **Activities**.
11. Under **Tools and callable revisions**, select the entry that starts with `workflow:review-agenda@`.
12. Select **Add port: Done**.
13. Select **Remove obsolete port: done**.

![The call inspector offers a new Done port for the selected child revision.](images/call-ports.png)

### Connect the activities

14. Select **Workflow Input**.
15. Expand `done` under **Outcome routes**.
16. Set **Destination** to **Call workflow**.
17. Select **Call workflow**.
18. Set the **Done** destination to **Return**.
19. Set **Workflow input mode** to `reference`.
20. Choose **Workflow Input · done · string** under **Workflow input binding**.

![Workflow input binding reads the string from the Workflow Input activity.](images/call-input.png)

21. Select **Return**.
22. Choose the **Call workflow** boolean output under **Return value binding**.

The output name can include a long port ID. Identify the source by its activity title and type.

![The parent runs Call workflow before Return. The Return inspector selects the child result.](images/call-binding.png)

### Test the parent

1. Validate the parent.
2. Publish it.
3. [Create a session](operations.md#create-a-session) with `agenda-check`.
4. Enter `the workshop agenda`.
5. Press Enter.
6. Approve the request.
7. Check that the parent returns `true`.
8. Open **Execution details**.
9. Select the **Child** link to inspect the agenda review.

![The parent execution shows the completed child link below Activity occurrences.](images/child.png)

The caller needs permission to invoke the workflow and delegate each resource. Orux limits each grant to the permissions of both parties.

The parent uses the exact child revision you selected. To pick up changes, select the newer revision on the call block. Publish the parent again. The next run of the published parent uses that update.

## Set up a workflow for reuse

Use **Contract** on the child draft to give it a description, declare its input and define the named outcomes it can return. Limit its resource access to what the child needs. Validate and publish, then connect the child's outcomes in the parent. For the caller, each named child outcome supplies its own route and result.

For model-driven selection, assign the published workflow revision to a **Managed Agent**, **Custom Agent** or **Intelligent Dispatch** under **Tools and callable revisions**. Choose a model with tool calling. Give the workflow a description that helps the model decide when to use it. The caller's permission to use the workflow and the child's permission to use its own resources are checked separately.

## Inspect and operate

Find child executions and their results from the parent's execution details. A cancellation request for the parent is propagated to live children. Review their recorded states before repeating an external action.

The default limits are depth 4, 32 child admissions per root, 8 outstanding children and 8 proposals per batch. Administrators can find the `invocation` settings with `orux config reference`. The whole tree shares resource budgets. See the [API reference](api.md#callable-workflow-runs) for child paging and usage queries and the [workflow data reference](typed-workflows.md) for outcome contracts and bindings.
