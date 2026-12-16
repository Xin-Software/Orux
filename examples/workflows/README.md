# Editable workflow examples

For a first workflow, follow the [agenda review tutorial](../../docs/getting-started.md#create-the-review-workflow). To load one of these files, select **Create workflow**, then choose **Import draft**. Validate and publish it from the editor. An API client can use `workflow/manage/save`, `workflow/manage/check` and `workflow/manage/publish`.

![The new workflow form includes Import draft below the template selector.](../../docs/images/import.png)

- [approve-request.json](approve-request.json) asks for confirmation before returning the request text.
- [read-review.json](read-review.json) returns a configured skill's text. The server must have the skill available and your workflow must have permission to read it.

See [Build and edit workflows](../../docs/workflows.md) and the [workflow data reference](../../docs/typed-workflows.md) for contracts and bindings.
