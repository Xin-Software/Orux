# Typed tool compositions

Configure the authorised workspace and provider before publication.
The review loop requires a direct project and an MXC environment.
Its verification step runs Python tests with Shell authority.
Only grant Shell if you trust the workflow with arbitrary commands in that environment.
The editing agent receives only the selected workspace tools.

Publish `independent-review` first. Select its exact published revision on the Call Workflow activity in `reviewed-workspace-iteration`, then publish that iteration. Select the iteration's exact revision on the Loop activity in `reviewed-workspace`. Replace the visible `SELECT-PUBLISHED-REVISION` placeholders through those activity selectors.

Use **Advanced** mode to check each [call and its bindings](../../../docs/workflow-invocation.md).
The screenshot shows the same revision selector with a sample agenda workflow.

![Call workflow shows the revision list and the controls for matching outcome ports.](../../../docs/images/call-ports.png)

The review loop carries an explicit task, attempt count and feedback object. Each iteration works, verifies and calls the independent review. It returns findings when review and verification succeed, repeats after rejection, and returns unresolved findings after two attempts. Operational failures propagate separately. Loop-local activity results never supply a later iteration.

`workspace-assistant` explicitly assigns its tools and skill.
The `statistics` and `file-processing` examples require compiled fixtures from the ModuleAuthoring qualification host with `ORUX_TEST_TOOLS=1`.
Production servers omit these fixtures.
