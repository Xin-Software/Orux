[Documentation](README.md)

# Build and edit workflows

Use the workflow editor when you want the same steps to apply to each new request. Start with the [meeting agenda review](getting-started.md#create-the-review-workflow) if you have yet to publish a workflow.

## Change the approval question

This example updates the agenda review so the person answering knows what to check. You need the published `review-agenda` workflow.

1. Open `review-agenda` from the workflow library.
2. Select the **Confirmation** block. In **Question**, add `Check the topics and timing. ` before the existing question. Keep the text inside the double braces. It inserts the agenda description supplied in the session.
3. Select **Save draft**, then **Validate**. Select **Test** and confirm to open a session for the saved draft. Enter `the revised planning agenda` in the input box and choose the **Start workflow** arrow. You should see **Check the topics and timing. Approve the revised planning agenda?**
4. Select **reject** and check that the result is `false`. Return to the editor through **Workflows**. Select **Publish** and confirm when you are ready to use this version in new sessions.

A test runs the workflow with your current access and can make real calls to configured models or tools. Use sample input and check the resources assigned to the draft before testing it.

## Connect activities and pass information

The **Editor mode** selector changes how you edit connections. Your browser remembers your choice. Switching modes preserves the workflow.

In **Default** mode, connecting an outcome also supplies its value to an empty, compatible input. Disconnecting the route clears its matching direct binding. The editor preserves separate bindings, templates and explicit values.

| Line | Meaning |
| --- | --- |
| Solid accent | The connection carries execution and data. |
| Solid muted | The connection controls execution only. |
| Dashed | The receiving activity reads data through a separate route. |

In **Advanced** mode, use **Canvas relationships** to edit execution, typed data or cancellation independently. Use the inspector to configure custom bindings. For example, a publishing activity can run after approval and read a document from an earlier activity.

- Choose a step from **Activities** to add it to the canvas. **Workflow Input** receives the value supplied at the start and **Return** produces the final result.
- Select a block to edit its settings. Connect one of its outcomes by dragging from its output port to the next block, or choose the **Destination** in **Outcome routes**. An outcome is a path the block can take, such as `approve` or `reject`.
- Use **Confirmation** for a yes-or-no decision, **Choice** to offer several answers, or **Condition** to compare values automatically. Connect each outcome that the workflow should handle.
- To pass data manually in **Advanced** mode, select a binding in the receiving block's settings. A binding tells Orux where a value comes from, such as the workflow input or an earlier block's result. Where available, **Insert binding** adds a value to a text template.
- Use **Variables** when a value needs a name for use in several steps. A **Run** variable belongs to one execution. A **Session** variable can carry information to a later input in the same session.
- Use **Contract** to set the accepted input and the named outcomes and values returned by the workflow.

**Validate** reports missing routes, unavailable data and incompatible values. If an input depends on a step that runs on only one path, supply it on that path or restructure the workflow so it is available where needed. [Workflow data reference](typed-workflows.md).

## Publish, inspect or restore a revision

1. Use **Save draft** to keep work in progress. If someone saved a newer draft while you were editing, compare the saved version in another tab before editing again. Keep your original tab open to retain your unsaved changes.
2. Use **Validate** and **Test** before choosing **Publish**. Publication creates a fixed revision. Each run keeps the revision it started with.
3. Use **History** to inspect an older revision. **Restore as draft** gives you an editable copy. Validate and publish that draft to make it available for future sessions.

You can also import an [editable example](../examples/workflows/README.md) with **Create workflow → Import draft**.

Next, [reuse a workflow inside another workflow](workflow-invocation.md) or [give a workflow a tool](tools.md).
