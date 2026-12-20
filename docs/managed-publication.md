# Publish an agent-managed workflow

Use these WebSocket operations with [scoped management tokens](grants.md).

## Approve one workflow

The operator first publishes a callable workflow through the designer.
The operator designates it for agent management by granting `workflow/manage/revise` for its exact workflow ID.
This permission lasts until expiry or revocation.
Revoke the grant before you repurpose the workflow or reuse its ID.

Both revisions must use only Workflow Input and Return activities.
Neither callable contract can request grants.
The service protects built-in workflows and every workflow that has served as a brain.
Only the operator can activate a brain.

## Publish a revision

The operator calls `workflow/manage/get` with the workflow ID in `id`.
Give the agent the current design, published version and draft revision.
Keep the operator token private.

The agent calls `workflow/manage/revise` with these fields.

| Field | Value |
| --- | --- |
| `id` | The approved workflow ID |
| `published` | The current published version |
| `revision` | The current draft revision |
| `design` | The complete proposed designer graph |
| `dataVersion` | The number 2 |
| `rationale` | The reason for the change, up to 1024 characters |
| `evidence` | Supporting observations or references, up to 1024 characters |

The service checks the graph and rejects stale revisions or unpublished edits.
The service checks the grant again before it replaces the workflow file.
The response contains the updated draft with its new `basis` and `revision`.
Existing runs retain their pinned versions.

## Compare and restore

The operator calls `workflow/manage/compare` with `id` and the managed publication's `version`.
The response shows the designs in `before` and `after`.
It includes the previous version, publication time, rationale and evidence.
The `author` field identifies the grant that published the change.
If multiple managed publications produced the same version, the service returns the latest one.

To restore the previous design, revoke the publication grant.
Check the current draft for unpublished edits.
Save the `before` graph with `workflow/manage/save` and the current revision and published version.
Set `dataVersion` to 2.
Use the returned revision and current published version for `workflow/manage/check`.
Publish the checked draft with `workflow/manage/publish`.
