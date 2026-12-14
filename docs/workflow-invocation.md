[Documentation](README.md)

# Reuse a workflow

Use **Call workflow** to run an existing set of steps from another workflow. The workflow that calls it is the **parent**. The called workflow runs as a **child execution** and returns a result to the parent.

The parent releases its worker slot while it waits for the child. The child has separate requests and execution records. [Configure child sessions and resource grants](environments.md#delegating-work).

## Reuse the agenda review

You need operator access and the published [agenda review](getting-started.md#create-the-review-workflow). It accepts an agenda description and returns an approval value of `true` or `false`.

1. In **Workflows**, select **Create workflow**. Use `agenda-check` for **Workflow ID**, `Agenda check` for **Title** and **Workflow Input and Return** for **Template**. Select **Create draft**.
2. Open **Contract**, expand **Done** and select `boolean` under **Outcome type**. The parent can now return the child's true-or-false result.
3. Add **Call workflow** from **Activities**. Under **Tools and callable revisions**, choose the entry beginning with `workflow:review-agenda@`. Select **Add port: Done**, then **Remove obsolete port: done**. This gives the call an output matching the selected child's **Done** outcome.
4. Select **Workflow Input** on the canvas and open its `done` route under **Outcome routes**. Set **Destination** to **Call workflow**. On the call block, set the **Done** route's **Destination** to **Return**.
5. On the call block, set **Workflow input mode** to `reference` and choose the **Workflow Input** block's `done` output under **Workflow input binding**. In **Return**, point **Return value binding** to the **Call workflow** block's **Done** output. The bindings may display activity IDs. Select the entries for those two blocks.
6. Validate and publish. Stay in the operator workspace, start a **New session** for `agenda-check` and enter `the workshop agenda` in **Answer**. Select **Start workflow**.
7. Approve the request. The parent returns `true`. In **Execution details**, open the **Child** link to see the agenda review's own result and activity records.

The caller needs permission to invoke the workflow and delegate each resource. Orux limits each grant to the permissions of both parties.

The parent uses the exact child revision you selected. To pick up changes, select the newer revision on the call block and publish the parent again. A new parent session uses that update.

## Set up a workflow for reuse

Use **Contract** on the child draft to give it a description, declare its input and define the named outcomes it can return. Limit its resource access to what the child needs. Validate and publish, then connect the child's outcomes in the parent. For the caller, each named child outcome supplies its own route and result.

For model-driven selection, assign the published workflow revision to a **Managed Agent**, **Custom Agent** or **Intelligent Dispatch** under **Tools and callable revisions**. Choose a model with tool calling. Give the workflow a description that helps the model decide when to use it. The caller's permission to use the workflow and the child's permission to use its own resources are checked separately.

## Inspect and operate

Find child executions and their results from the parent's execution details. A cancellation request for the parent is propagated to live children. Review their recorded states before repeating an external action.

The default limits are depth 4, 32 child admissions per root, 8 outstanding children and 8 proposals per batch. Administrators can find the `invocation` settings with `orux config reference`. The whole tree shares resource budgets. See the [API reference](api.md#callable-workflow-runs) for child paging and usage queries and the [workflow data reference](typed-workflows.md) for outcome contracts and bindings.
