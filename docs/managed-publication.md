# Publish an agent-managed workflow

Use these WebSocket operations with [scoped management tokens](grants.md).

## Approve one workflow

For an existing procedure, the operator first publishes a callable workflow through the designer.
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

The sequential brain receives a bounded list of authorised procedures when it processes an operator message.
The conversation receives the workflow ID, draft revision, published version and data version.
The procedure design activity also receives the published graph.
The sequential workflow calls **Design a tested procedure** when **Reason and act** returns `DESIGN_PROCEDURE`.
The brain can return a handled disposition with one `procedure` request.
For revisions the request adds representative `tests` to the fields from `workflow/manage/revise`.
For example, the brain can add a formatting step to an existing report workflow.
Orux validates the entire disposition before starting the trials.
It checks the active brain, grant, tested revision, operator draft and promises again before publication.
An invalid resolution, conflicting prediction or failed trial leaves the procedure and commitments unchanged.

The disposition can include promises, predictions and resolutions that depend on successful publication.
Orux commits those changes with the publication audit and the decision checkpoint.
To make an independent prediction before the action, use **Agent records** with the `obligations` operation first.
That prediction survives unsuccessful publication.

After interruption, Orux reconciles the replacement file with its publication journal.
It uses the saved decision to finish delivery without repeating the publication or its commitments.
A committed publication fixes the reply for that activation. Optional learning can still fail independently.
The approval excludes integrations, internal events and other brain versions.

Call `brain/authority` with only the active `version` to remove the binding.
Removing the binding leaves the original grant active for its other callers.
Use `token/revoke` to revoke the grant for all callers.

## Create and test a procedure

Issue a `workflow/manage/create` scope for an unused workflow ID.
Bind the grant through `brain/authority` as described above.
For example, these scopes allow creation and subsequent revision of one report formatter.

```json
[
  {"operation": "workflow/manage/create", "resource": "heading"},
  {"operation": "workflow/manage/revise", "resource": "heading"}
]
```

Creation alone grants no revision authority. Revision alone grants no creation authority.
Orux protects existing drafts, published histories, built-ins and brain workflows.
The creation scope only works through an authorised brain. It grants no direct management request.

The workflow receives an available ID with `create: true` and `dataVersion: 2`.
It returns those fields under `procedure` with a complete designer graph in `design`, rationale, evidence and tests.
For example, the formatter can supply these tests.

```json
[
  {"input": "One", "expected": "Report: One"},
  {"input": "Two", "expected": "Report: Two"}
]
```

The **Checkpoint decision** activity requires one to eight examples within the configured child execution limits.
Orux stages an unpublished revision without overwriting the operator draft.
It runs each input through a pinned child workflow and compares the typed output with `expected`.
All examples must pass. Orux checks the tested version, draft and authority again before publication.
A failed example leaves the working version available.
Revocation can interrupt an active trial. Inspect any uncertain execution before restoring the coordinator.
Example coverage depends on workflow judgement.

The published version appears in the ordinary designer and callable catalogue.
Select the pinned revision through **Call workflow** to use it in a later brain design.
The operator still approves activation of that design.
The comparison evidence includes the supporting reason and child run IDs.
Keep the combined evidence within 1024 characters.
For a first publication the previous version and design are empty.
To withdraw it, revoke authority and unpublish the procedure.

## Revise directly

The existing `learn` operation and direct management interface still support a grant for revision without tests.
Use `checkpoint` for tested changes.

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
