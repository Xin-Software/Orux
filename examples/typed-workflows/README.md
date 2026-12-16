# Editable typed workflow examples

Import these documents through the web workflow editor. They are authoring graphs, not raw Elsa definitions. All use typed data, explicit token scheduling, one Workflow Input and declared terminal Return outcomes.

Use **Create workflow → Import draft**. Select **Advanced** to edit individual bindings.
See [editing data routes](../../docs/workflows.md#check-which-value-a-workflow-returns).

![The new workflow form includes Import draft.](../../docs/images/import.png)

- Start with `explicit-boundary`, `choice-ports`, `named-outcomes`, `bounded-comparison`, `parallel-join` or `construct-values`.
- Publish `counter-iteration` before `counter`, and `retry-count-iteration` before `retry-count-input`. Select the resulting exact callable revision in the parent Loop.
- The review and optional tool summary examples use compiled fixtures from the ModuleAuthoring qualification host. Set `ORUX_TEST_TOOLS=1` for that host. Register `review-result.json` with `orux types register`. Grant the required tools explicitly.
- Publish `optional-approval` and `collection-review` before selecting them in `approval-agent` or `governed-reviews`. Replace placeholder callable selections through the activity inspector; configure each callable's workflow-owned arguments independently.
- Select available provider/model resources in `dynamic-model` and Agent examples. Grant resources explicitly; the examples never confer authority by their type contracts.

Operational-only Return nodes propagate Failure or Cancelled without selecting an application outcome. Recovery bindings are explicit. Race requires settlement before Return. These documents require fresh typed-only development state; no old-definition migration is provided.
