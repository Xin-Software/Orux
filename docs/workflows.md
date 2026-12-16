[Documentation](README.md)

# Build and edit workflows

Use the workflow editor when you want the same steps to apply to each new request. Start with the [meeting agenda review](getting-started.md#create-the-review-workflow) if you have yet to publish a workflow.

## Change the approval question

This example updates the agenda review so the person answering knows what to check. You need the published `review-agenda` workflow.

If you chose another ID, use that ID throughout this guide.

1. Open **Workflows**.
2. Select `review-agenda` in the library.
3. Select **Confirmation** on the canvas.
4. Add `Check the topics and timing.` and a space at the start of **Question**.

Keep the text inside the double braces. It inserts the agenda description.
Your activity ID can differ from the example.

![The Confirmation inspector keeps the original reference after the new instruction.](images/edit-question.png)

5. Select **Save draft**.
6. Select **Validate**.
7. Select **Test**.
8. Confirm the test.
9. Enter `the revised planning agenda` in the test session.
10. Press Enter.

![The pending request includes the added instruction and the revised agenda.](images/draft-test.png)

11. Select **reject**.
12. Check that the result is `false`.
13. Reopen the draft through **Workflows**.
14. Select **Publish**.
15. Confirm publication when you want new runs to use this revision.

A test runs the workflow with your current access and can make real calls to configured models or tools. Use sample input and check the resources assigned to the draft before testing it.

The draft test session has no execution environment.
For Shell, follow [Test a workflow that requires an environment](tools.md#test-a-workflow-that-requires-an-environment).

## Connect activities and pass information

The **Editor mode** selector changes how you edit connections. Your browser remembers your choice. Switching modes preserves the workflow.

In **Default** mode, the editor connects an outcome to an empty, compatible primary input. Disconnecting the route clears its matching direct binding. The editor preserves separate bindings, templates and explicit values.

| Line | Meaning |
| --- | --- |
| Solid accent | The connection carries execution and data. |
| Solid muted | The connection controls execution only. |
| Dashed | The receiving activity reads data through a separate route. |

### Check which value a workflow returns

In this example, **Text input** asks a question before **Return** runs.
The dashed line goes directly from **Workflow Input** to **Return**.
The workflow returns the original question. It ignores the answer.

![Default shows a dashed route from Workflow Input to Return and a solid execution route through Text input.](images/divergent.png)

To return the answer instead, change the binding.

1. Set **Editor mode** to **Advanced**.
2. Select **Typed data** under **Canvas relationships**.
3. Select **Return**.
4. Check **Return value binding**.

![Typed data shows the original source and its name in the Return inspector.](images/advanced.png)

5. Select **reference** under **Return value mode** if necessary.
6. Choose **Text input · done · string** under **Return value binding**.
7. Check the source after reopening **Typed data**.

![The data route now starts at Text input. The Return inspector shows the new binding.](images/binding.png)

A binding identifies a value by activity title, output and type.
Duplicate titles include IDs. Rename activities to make the sources easy to identify.
For an assistant, check **Prompt binding** in the same way.

![The Assistant prompt reads the string from Workflow Input.](images/prompt.png)

**Execution** controls which step runs next. **Typed data** controls which value a step reads.
**Cancellation** controls which activities receive cancellation signals.
You can edit them separately in **Advanced** mode.
For example, publication can follow approval and still read the document from an earlier drafting step.

### Add an activity

Open **Resources → Activities** to check the inputs and outputs that your server supports.

![The activity catalogue lists inputs and outputs for each step.](images/activities.png)

Return to your workflow draft.

1. Select an activity under **Activities**.
2. Select its block to edit the settings.
3. Drag an output port to the next block.
4. Repeat for each outcome that needs a destination.

You can also expand a route under **Outcome routes**. Choose **Destination** there.
Use **Confirmation** for approval, **Choice** for several answers or **Condition** for an automatic comparison.
In **Advanced** mode, use **Insert reference** where available to insert a source into a template.

![The Default canvas shows both Confirmation outcomes and their destinations in the inspector.](images/workflow-editor.png)

### Keep a value for another step

Open **Variables** to add a named value. Expand the variable to set **Scope**.
Use `run` for one execution. Use `session` to share the value with later runs in the same session.

![The expanded reviewCount variable shows its integer type and run scope.](images/variables.png)

Use **Contract** to set the input type and named outcomes.
See [Reuse a workflow](workflow-invocation.md#reuse-the-agenda-review) for an example.

**Validate** reports missing routes, unavailable data and incompatible values. If an input depends on a step that runs on only one path, supply it on that path or restructure the workflow so it is available where needed. [Workflow data reference](typed-workflows.md).

## Publish, inspect or restore a revision

1. Use **Save draft** to keep work in progress. If someone saved a newer draft while you were editing, compare the saved version in another tab before editing again. Keep your original tab open to retain your unsaved changes.
2. Validate the draft. Test it with sample data where possible. Publication creates a fixed revision. Each run keeps its original revision.
3. Use **History** to inspect an older revision. **Restore as draft** gives you an editable copy. Validate the draft. Publish it for future runs.

![Revision history shows an earlier publication and Restore as draft.](images/history.png)

## Import an example

1. Open **Workflows**.
2. Select **Create workflow**.
3. Select **Import draft**.
4. Choose an [editable example](../examples/workflows/README.md).
5. Check the imported graph before validation and publication.

![The file chooser and Import draft control appear below the template list.](images/import.png)

Next, [reuse a workflow inside another workflow](workflow-invocation.md) or [give a workflow a tool](tools.md).
