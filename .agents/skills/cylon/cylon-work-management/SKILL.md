---
name: cylon-work-management
description: "Use Cylon to prepare work items, track executions, record reviews, and recover blocked or failed work."
---

# Manage Cylon work

Read the shared [HTTP protocol](../using-cylon/references/http.md) first.
Discover the API with [using-cylon](../using-cylon/SKILL.md#api-discovery).
List items with `GET /api/work-items?page=1&pageSize=25`. Follow pagination.
Read the item and its current ETag before each mutation.

## Current work, execution, and review routes

Every listed write requires root `attribution`, matching `Origin`, and JSON.
Existing-item writes also require `If-Match`.
Creation does not require `If-Match`.

| Method and route | Operation |
|---|---|
| `POST /api/work-items` | Create an item. |
| `GET /api/work-items` | List items. |
| `GET /api/work-items/{id}` | Read an item and its `ETag`. |
| `POST /api/work-items/{id}/ready` | Mark ready. |
| `POST /api/work-items/{id}/block-routing` | Record a routing blocker before dispatch. |
| `POST /api/work-items/{id}/unblock` | Unblock. |
| `POST /api/work-items/{id}/cancel` | Cancel. |
| `PUT /api/work-items/{id}/difficulty` | Set the first difficulty rating. |
| `PUT /api/work-items/{id}/dependencies` | Replace dependencies. |
| `PUT /api/work-items/{id}/verification-criteria` | Replace criteria. |
| `POST /api/work-items/{id}/decomposition` | Create child items. |
| `POST /api/work-items/{id}/executions` | Start an execution. |
| `POST /api/work-items/{id}/executions/{executionId}/complete` | Complete an execution. |
| `POST /api/work-items/{id}/executions/{executionId}/model-mismatch/recover` | Resolve a completed attempt’s model mismatch. |
| `GET /api/work-items/{id}/executions` | Read execution history. |
| `POST /api/work-items/{id}/executions/{executionId}/review/success` | Review a successful execution. |
| `POST /api/work-items/{id}/executions/{executionId}/review/failure` | Review a failed execution. |
| `POST /api/work-items/{id}/executions/{executionId}/review/decompose` | Review failure and create recovery children. |
| `GET /api/work-items/{id}/reviews` | Read review history. |

`attribution.kind` accepts lowercase `human` or `agent`.
The optional `label` describes the caller and does not authenticate it.
Human and agent callers have the same work permissions.
Do not use actor IDs or `X-Cylon-Client` to select an identity.
Actor provisioning and browser-selection routes return `410 actor_api_retired`.
Legacy actor reads remain available.

## Create and prepare work

Set `CYLON_URL` from successful `cylon start` or running `cylon status`.
The address has a dynamic port.
Do not hard-code it.
These examples assume that API discovery checked the current OpenAPI schemas.

### Difficulty rubric

Rate the reasoning needed to deliver the item's full outcome from its current scope and Plan.
Use the hardest part that can affect the outcome.
Priority and duration are separate.

| Rating | Use when |
|---|---|
| Low (`low`) | The Plan is clear, and the implementation follows an established pattern within a module. Existing Standards directly guide the change. |
| Medium (`medium`) | The Plan is clear, and the work requires several coordinated changes or familiar decisions about a module interface. |
| High (`high`) | The work requires substantial investigation to resolve Plan questions, change shared interfaces, or verify behaviour across several modules. |
| Very high (`veryHigh`) | The Plan leaves major behaviour decisions open, or the work requires novel trade-offs about seams with system-wide effects. |

Supply a rating for every item you create with agent attribution.
Human callers can omit the rating.
List and detail responses use `null` for an unrated item.

Create one item:

```sh
curl -i --silent --show-error "$CYLON_URL/api/work-items" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -d '{"planId":"<plan-guid>","title":"Validate input","description":"Reject invalid input within the agreed plan scope.","kind":"implementation","difficulty":"low","attribution":{"kind":"agent","label":"copilot"}}'
```

Replace the example `planId` with the selected plan ID.
For an intentionally unlinked item, omit the field or send `null`.
The API checks the GUID format and rejects empty GUIDs.
Confirm the referenced plan exists before linking work.
The API has no operation to change an item's plan.
Children inherit the plan ID of their parent.
Dependencies must have the same plan ID.

Creation returns `201 Created`, an ID, and a `Location` header.
Work-item kinds are `general`, `discovery`, `design`, `implementation`, and `documentation`.
Read the item and capture its quoted `ETag`:

```sh
curl -i --silent --show-error "$CYLON_URL/api/work-items/$ITEM_ID"
```

The detail includes identity, title, description, version, status, kind, dependencies, and criteria.
It also includes difficulty, parent, timestamps, current execution, and attempt count.
Use its `ETag` in `If-Match` for the next mutation.

Replace verification criteria with one complete array:

```sh
curl -i --silent --show-error -X PUT \
  "$CYLON_URL/api/work-items/$ITEM_ID/verification-criteria" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -H "If-Match: $ITEM_ETAG" \
  -d '{"verificationCriteria":[{"id":"a16713e1-96aa-49c3-9027-2d21cc9ea844","description":"The API rejects invalid input.","verificationMethod":"automated","verificationHint":"Run the focused validation test."}],"attribution":{"kind":"agent","label":"copilot"}}'
```

Generate a GUID for each new criterion.
Preserve the IDs of retained criteria because this operation replaces the full array.
Read the item again and use its new quoted `ETag`.

Mark the item ready:

```sh
curl -i --silent --show-error -X POST "$CYLON_URL/api/work-items/$ITEM_ID/ready" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -H "If-Match: $ITEM_ETAG" \
  -d '{"attribution":{"kind":"agent","label":"copilot"}}'
```

Read the item again and confirm its stored status.
Every later mutation needs the newest `ETag`.
Dependencies and criteria replace their complete arrays.
Preserve entries that must remain.
Decomposition uses temporary child `referenceId` values, not an `id` property.
The server replaces child references with generated IDs.
Read created children before using their stored identities.

Rate every agent-created child from its own scope.
The parent keeps its rating.
The API rejects the entire request if an agent-created child omits its rating or a child has an invalid rating.

For example, rate a child that adds a validation rule in an existing module as Low:

```json
{
  "attribution": { "kind": "agent" },
  "children": [
    {
      "referenceId": "22222222-2222-4222-8222-222222222222",
      "parentId": "33333333-3333-4333-8333-333333333333",
      "title": "Add the validation rule",
      "description": "Follow the validation pattern in the module.",
      "kind": "implementation",
      "difficulty": "low",
      "dependencies": [],
      "verificationCriteria": []
    }
  ]
}
```

Replace `parentId` with the parent item's ID.

## Confirm difficulty before delegation

Before you hand off a work item, read its detail and confirm it is eligible for delegation.
Check that it is Ready or Rejected, has no pending execution or review, and all its dependencies are Done.
If it has a rating, use the saved value.
If it is unrated, use the [difficulty rubric](#difficulty-rubric) to choose a rating.
Save it with the quoted ETag from the detail response:

```sh
curl -i --silent --show-error -X PUT "$CYLON_URL/api/work-items/$ITEM_ID/difficulty" \
  -H "Origin: $CYLON_URL" -H "If-Match: $ITEM_ETAG" -H 'Content-Type: application/json' \
  -d '{"difficulty":"medium","attribution":{"kind":"agent"}}'
```

Read the item again to confirm its saved rating and recheck eligibility before handoff.
After a conflict, stale version, or uncertain write, read the item again before you decide whether to retry.
If another caller saved a rating, use that value.
If the item is still unrated and eligible, use its current scope and ETag before you retry.
Pause handoff if Cylon cannot confirm a saved rating or the item is no longer eligible.

## Resolve the model route at handoff

After you confirm the saved difficulty, read `GET /api/work-items/{id}/handoff`.
Use the ID of the work item you will delegate, including when it is a child.
If Cylon rejects the handoff, read the item again before you decide how to proceed.
When `model` is null, use the harness default without a model override or a model-selection prompt.
A configured model carries the host's `strictModelEnforcement` setting.
Keep the response ETag and `routingVersion` for that handoff.

## Dispatch the implementer

1. Read the active harness's delegation tool schema and available named agent configurations.
   Pass the configured identifier or alias through a supported structured model argument.
   Alternatively, select a named agent whose active configuration verifies the requested model.
   A provider name alone does not confirm capability.
   For a null route, use the default delegation call without a model override or model prompt.
2. Read the item and its execution history before dispatch.
   Keep the quoted ETag, attempt count, and existing execution IDs.
   Give the handoff a unique start attribution label.
   Pass the item ID and this label to the implementer.
   For a routed attempt, pass the requested model as execution record metadata.
3. For a configured route, apply [the pre-work routing checks](#check-the-model-before-work).
4. Invoke the native delegation tool when the routing checks permit it.
   Keep the tool call ID and child ID when available.
   If the harness rejects the model and confirms no child started, [record the routing block](#check-the-model-before-work).
   For other known launch failures, report the harness error and leave the item unchanged.
   If dispatch remains uncertain, [reconcile the outcome](#reconcile-an-uncertain-dispatch).
   Require the implementer to [start and verify its execution](#start-complete-and-review-an-execution) before it changes any files.
   The implementer must stop if another execution is already current.
   Require the implementer to return its execution ID, result, and verification evidence.
   The orchestrator records completion after checking model evidence.

### Check the model before work

Use the default call for a null route.
For a configured route, check whether the harness supports the requested model.
Use the harness's alias mapping to compare the requested and selected models.
Treat a model-specific rejection or an unavailable model as an unsupported request.

Block an unsupported request or a confirmed pre-work substitution.
For a strict route, require confirmation of the selected model before giving the child any work.
Use a harness preflight or gated handoff only if the harness can hold the child before work.
If confirmation is unavailable before work, block the route before assigning any work.
A structured override, named agent configuration, or startup echo establishes only the request.
The tested Codex CLI and Copilot CLI surfaces lack verified pre-work confirmation.
Copilot's child `model.call_start.model` shows the selected model when the first call starts.
Its assistant message and completion evidence arrive later.
These signals cannot authorize strict dispatch on the tested surface.

For a non-strict route, an accepted override without confirmation can proceed.
Record the requested model and keep the actual model `unknown` until qualifying evidence arrives.
If dispatch is ambiguous, use [the reconciliation steps](#reconcile-an-uncertain-dispatch) before any routing write or retry.

To record a pre-dispatch block, read the item and execution history again.
Use this operation only when the item is Ready or Rejected and has no current execution.
Confirm that the handoff did not begin work.
Send `POST /api/work-items/{id}/block-routing` with the handoff ETag in `If-Match`.
Include `requestedModel`, `harness`, `reason`, `routingVersion`, and root `attribution` in the JSON body.
For a confirmed substitution, include the selected model in the reason.
After a stale version or uncertain write, reconcile the item and execution history.
Read the handoff again before you reassess any block.
Read the item to confirm the Blocked status and report the reason to the user.
After the user resolves the cause, use the existing `/unblock` transition with the current ETag.
Read the handoff again before dispatch.

### Reconcile an uncertain dispatch

After a timeout or lost response, check harness status or events for the original call and child.
Read the Cylon item and execution history for a start with the handoff label.
A start write confirms an execution only.
If the harness confirms acceptance, apply the routing policy to the existing child.
Require pre-work confirmation before assigning work on a strict route.
If the harness confirms no launch, check that no execution started before you consider retrying.
Recheck eligibility and the model route before retrying.
If either check leaves dispatch uncertain, report the available call, child, item, and execution IDs.
Wait for evidence without retrying or changing item status.

### Record delegated model evidence

Use structured harness evidence that identifies the model used by this child or delegation call.
An accepted override or verified named agent establishes the request only.
Ignore model names in prompts and child prose.
For Copilot, correlate `model.call_start.model` or `assistant.message.model` through `parentToolCallId`.
A correlated `subagent.completed.firstDispatchedModel` also identifies the first model used.
Ignore the echoed `model` field in Copilot subagent lifecycle events.
Use these Copilot signals when the active integration exposes the JSONL stream or equivalent child events.
The native task result alone does not expose those signals.
Keep the actual model unknown when the harness only returns the child answer.

Record known evidence on an open routed attempt with `PUT /api/work-items/{id}/executions/{executionId}/model`.
Send `actualModel`, root attribution, and the current item ETag.
Read history to verify the stored model.
If evidence first arrives at completion, include `actualModel` in the completion request for the routed attempt.
Keep the model `unknown` when no qualifying evidence is available.
Use harness rules to resolve alias compatibility.
Follow [model mismatch completion](#complete-and-recover-a-model-mismatch) when harness evidence confirms an incompatible model.

## Start, complete, and review an execution

Execution starts require a ready or rejected item without a pending execution or review.
Dependencies must be complete before an execution starts.
Agent starts require nonblank `provider` and `model` strings.
Use the provider for this run when known.
Use `model: "unknown"` for delegated work unless structured evidence already identifies the child's actual model.
For routed attempts, add the configured identifier or alias as `requestedModel` to the start body.
Omit `requestedModel` on the default path.
For other executions, use the confirmed model when known.
Send the literal `unknown` for each unavailable value.
Do not infer values from profile defaults or `Auto`.
Use `Auto` only when the user explicitly approved that value.
Human starts may omit provider and model or send them as `null`.

For example, start a routed execution with an unknown actual model and the current item `ETag`.

```sh
curl -i --silent --show-error -X POST \
  "$CYLON_URL/api/work-items/$ITEM_ID/executions" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -H "If-Match: $ITEM_ETAG" \
  -d '{"provider":"<provider or unknown>","model":"unknown","requestedModel":"<configured model>","attribution":{"kind":"agent","label":"<unique handoff label>"}}'
```

Replace the placeholders with values for this handoff.
Omit `requestedModel` when the handoff uses the harness default.
Do not submit placeholder text as execution metadata.
Starting an execution moves the item to `inProgress`.
Read the item and execution history after the start.
Confirm the stored status is `inProgress` and the current execution ID matches.
Confirm history stores the expected attempt number and start metadata.

After an ambiguous start write, compare the item and history with the reads taken before the write.
Use the new current and open execution if its attempt number, unique start label, and metadata identify this start.
Retry only if you establish that the first write did not commit and cannot still commit.
Before retrying, recheck eligibility and handoff and use the current ETag.
If you cannot establish the outcome, report uncertainty and wait before dispatch.

Complete the current execution using the newest item `ETag`:

```sh
curl -i --silent --show-error -X POST \
  "$CYLON_URL/api/work-items/$ITEM_ID/executions/$EXECUTION_ID/complete" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -H "If-Match: $ITEM_ETAG" \
  -d '{"outcome":"succeeded","summary":"The attempt completed.","attribution":{"kind":"agent","label":"copilot"}}'
```

Completion attribution is separate from start attribution.
Ordinary completion moves the item to `awaitingReview`.
For a confirmed mismatch, follow [model mismatch completion](#complete-and-recover-a-model-mismatch).
Read the item and execution history after completion.
Confirm the item is `awaitingReview` and history stores the outcome, summary, and completion attribution.
Execution completion and review use separate operations.

After an ambiguous model or completion write, read the item and history for the same execution ID.
Compare the stored model or completion fields with the submitted values.
Accept a confirmed match.
Retry only if you establish that the write did not take effect and the intended change remains valid.
If you cannot establish the outcome, report uncertainty and wait.

Review a successful execution with exactly one result per current criterion:

```sh
curl -i --silent --show-error -X POST \
  "$CYLON_URL/api/work-items/$ITEM_ID/executions/$EXECUTION_ID/review/success" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -H "If-Match: $ITEM_ETAG" \
  -d '{"criterionResults":[{"criterionId":"<criterion-guid>","passed":true}],"attribution":{"kind":"agent","label":"copilot"}}'
```

Replace the criterion placeholder with a real criterion ID.
Include every criterion exactly once.
An omitted, duplicate, or extra criterion result fails validation without recording a review.
Any failed result records `rejected`.
The review records `done` only when every result passes and all child branches meet completion rules.
Caller kind, label, and matching values do not prove independent review.
Read the item, execution history, and review history after each review.
Report `done` only after those reads confirm the valid review and stored item status.

An approved review with confirmed `done` status signals the orchestrator.
Send the work item ID to the orchestrator if another caller recorded the review.
If the orchestrator consumes `GET /api/work-items/changes`, use a committed change for a tracked item as a signal to re-read it.
The change event contains the item ID and version. Confirm `done` and the approval from Cylon before acting.
For a confirmed approval that moved the item to `done`, [run the retrospective handoff](references/work-item-retrospective.md).
Continue after the handoff without waiting for the reviewer.
An item rejected after a failed criterion review can start another execution.

Use `/review/failure` for failed or abandoned executions.
Supply `recoveryDecision`, `cause`, and `recommendation`.
`unresolved` and `cancel` decisions also require `recoveryReason`.
Use `/review/decompose` for an atomic failure review and recovery-child creation.
That request also requires `cause`, `recommendation`, `recoveryReason`, `resolutionIsClear`, and complete child specifications.

For example, rate a recovery child that needs coordinated fixes as Medium:

```json
{
  "attribution": { "kind": "agent" },
  "cause": "The tests found inconsistent validation.",
  "recommendation": "Align validation before retrying.",
  "recoveryReason": "The tests identify the affected paths.",
  "resolutionIsClear": true,
  "children": [
    {
      "id": "22222222-2222-4222-8222-222222222222",
      "parentId": "33333333-3333-4333-8333-333333333333",
      "title": "Align validation",
      "description": "Use the shared validation rule for both paths.",
      "kind": "implementation",
      "difficulty": "medium",
      "dependencies": [],
      "verificationCriteria": []
    }
  ]
}
```

Replace `parentId` with the reviewed item ID.
`retry` moves the item to `ready`.
`unresolved` moves the item to `blocked`.
`cancel` moves the item to `cancelled`.
Decomposition moves the parent to `ready` and adds the new children as prerequisites.
Check the item and review history after recovery.
Read the current execution ID and stored state after starting a retry or recovery execution.
Review attribution is separate from start and completion attribution.

There is no direct done-status route.
Only a valid review can set `done`.
Do not claim cancellation means completion.
Do not claim execution or review success without reading the stored result.

## Conditional writes and reconciliation

Use the quoted current item `ETag` in every existing-item write.
Do not add `expectedRevision` to a work-item request.
Successful mutations return an ID without a new `ETag`.
Fetch the item again before the next mutation.

On `412 stale_version`, fetch the item and reconcile concurrent changes.
On `428 precondition_required`, fetch the item and send its current `ETag`.
On `409`, report the domain conflict and stop the blocked action.
On a transport error or `5xx`, inspect item and execution history first.
Never blindly repeat a POST after an ambiguous response.
No idempotency key protects creation or execution requests.

Work lists return `page`, `pageSize`, `totalCount`, `unfilteredTotalCount`, `totalPages`, and `items`.
Optional filters are `status`, `kind`, and `parentId`.
Use only the operations in the running OpenAPI contract.
Report the item ID, current status, and missing capability for unsupported transitions.
Do not change storage directly.

### Complete and recover a model mismatch

Let the routed attempt finish when harness evidence confirms a mismatch after work starts.
Use the newest item ETag to complete the same attempt with its actual outcome and summary.
Set `modelMismatch` to `true` in that completion request.
Include `actualModel` if the known evidence is new.
Use the coordinator's own caller attribution when the coordinator completes the attempt.
Read the item and execution history after completion.
Confirm the item is `blocked` and its current execution ID identifies the completed attempt.
Confirm history preserves the outcome and both model values.
Wait for the user to choose retry or review.

The user can choose either action in the work item lifecycle panel.
The recovery route takes a fresh item ETag, human caller attribution, and `decision`.
Use `retry` to return to `ready` for a fresh attempt.
Use `review` to restore the same completed attempt to `awaitingReview`.
Confirm the normal review operation uses the original execution ID.
