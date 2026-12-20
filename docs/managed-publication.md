# Publish an agent-managed workflow

Use these WebSocket operations with [scoped management tokens](grants.md).

## Approve one workflow

The operator first publishes a callable workflow through the designer.
The operator designates it for agent management by granting `workflow/manage/revise` for its exact workflow ID.
This permission lasts until expiry or revocation.
Revoke the grant before you repurpose the workflow or reuse its ID.

Both revisions must be callable and use only data transformations.
Allowed activities include Workflow Input, Return, Format text, Convert, Construct Array, Construct Object, Fallback and Condition.
Variables must have run scope.
Neither callable contract can request grants.
The service rejects tools, file access and context workflows.
The service protects built-in workflows and every workflow that has served as a brain.
Only the operator can activate a brain.

## Let the brain improve a procedure

An operator can bind an existing publication grant to the active brain revision.
Use `brain/authority` with the `version` from `brain/status` and the `grantId` from `token/create`.
Use the identifier from `grant.id`. Keep the bearer token private.

The default brain receives a bounded list of authorised procedures when it processes an operator message.
Each entry includes the published design, workflow ID, draft revision, published version and data version.
The brain can return a handled disposition with one `procedure` request.
The request uses the same fields as `workflow/manage/revise`.
For example, the brain can add a formatting step to an existing report workflow.
Orux records any accompanying predictions and intentions before publication.
A conflicting prediction stops the change. A rejected publication leaves the original prediction available.
The runtime checks the active brain, grant and workflow again before publication.
The approval excludes integrations, internal events and other brain versions.

Call `brain/authority` with only the active `version` to remove the binding.
Removing the binding leaves the original grant active for its other callers.
Use `token/revoke` to revoke the grant for all callers.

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
