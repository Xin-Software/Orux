---
name: cylon-planning
description: "Use when implementation needs a Cylon plan, acceptance checklist, human agreement, scope revision, or closure."
---

# Plan implementation with Cylon

Read the shared [HTTP protocol](../using-cylon/references/http.md) first.
Discover the API with [using-cylon](../using-cylon/SKILL.md#api-discovery).
List plans with `GET /api/plans?page=1&pageSize=25`. Follow pagination.
Read the selected plan through `GET /api/plans/{id}`.
To verify current agreement, check that status is `agreed` and `agreedRevision` equals `revision`.

The agreement route records a state change and supplied caller claim.
It does not authenticate a person or verify human approval.
Attribute the API request to its actual caller.
Do not label an agent's request as `human` because a user approved the plan.

Plan `revision` and aggregate `version` are different counters.
Use the detail body's `revision` for `expectedRevision`.
Use the quoted `ETag` from the detail in `If-Match`.
Checklist additions, text edits, removals, and reordering change the content revision.
Checking or unchecking records progress, advances aggregate version, and emits an audit event.
Progress changes preserve the content revision and current agreement fields.
Setting the existing check state is a no-op with no counter or audit change.
A prior agreement does not approve a later content revision.
Do not report a matching agreement without checking the current detail.

## Current plan routes

Every listed write requires root `attribution`, matching `Origin`, and JSON.
Existing-plan writes also require `If-Match` and body `expectedRevision`.
Plan creation does not require either conditional field.

| Method and route | Operation |
|---|---|
| `POST /api/plans` | Create a plan. |
| `GET /api/plans` | List plans. |
| `GET /api/plans/{id}` | Read a plan and its `ETag`. |
| `PUT /api/plans/{id}/title` | Set the title. |
| `PUT /api/plans/{id}/body` | Set the body. |
| `POST /api/plans/{id}/checklist` | Add a checklist item. |
| `PUT /api/plans/{id}/checklist/{itemId}` | Edit a checklist item. |
| `DELETE /api/plans/{id}/checklist/{itemId}` | Remove a checklist item. |
| `PUT /api/plans/{id}/checklist/order` | Reorder checklist items. |
| `PUT /api/plans/{id}/checklist/{itemId}/checked` | Set checklist state. |
| `POST /api/plans/{id}/agreement` | Record agreement. |
| `POST /api/plans/{id}/withdrawal` | Withdraw agreement. |
| `POST /api/plans/{id}/close` | Close a plan. |
| `POST /api/plans/{id}/abandon` | Abandon a plan. |

`attribution.kind` accepts lowercase `human` or `agent`.
The optional `label` describes the caller and does not authenticate it.
Human and agent callers have the same plan permissions.
Do not use actor IDs or `X-Cylon-Client` to select an identity.

## Requests

Set `CYLON_URL` from successful `cylon start` or running `cylon status`.
The address has a dynamic port.
Do not hard-code it.
These examples assume that API discovery checked the current OpenAPI schemas.

Create a draft plan:

```sh
curl -i --silent --show-error "$CYLON_URL/api/plans" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -d '{"title":"Improve validation","body":"Scope: validate input. Exclusion: storage changes.","attribution":{"kind":"agent","label":"copilot"}}'
```

Creation returns `201 Created`, an ID, and a `Location` header.
Read the plan and capture its quoted `ETag`, `version`, and `revision`:

```sh
curl -i --silent --show-error "$CYLON_URL/api/plans/$PLAN_ID"
```

The detail includes title, body, checklist, status, version, revision, and agreement fields.
Each checklist item includes `id`, `text`, and `isChecked`.
Read the current detail again before each following mutation.

Add a criterion with current `PLAN_ETAG` and `PLAN_REVISION` values:

```sh
curl -i --silent --show-error -X POST "$CYLON_URL/api/plans/$PLAN_ID/checklist" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -H "If-Match: $PLAN_ETAG" \
  -d "{\"text\":\"Invalid input has a passing rejection test.\",\"expectedRevision\":$PLAN_REVISION,\"attribution\":{\"kind\":\"agent\",\"label\":\"copilot\"}}"
```

Use the actual current revision and quoted `ETag`.
Do not copy the example values into a real request.
All plan mutation bodies use the same `expectedRevision` and `attribution` fields.
Preserve the operation's other required fields.

After the user's decision, record agreement for the current revision:

```sh
curl -i --silent --show-error -X POST "$CYLON_URL/api/plans/$PLAN_ID/agreement" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -H "If-Match: $PLAN_ETAG" \
  -d "{\"expectedRevision\":$PLAN_REVISION,\"attribution\":{\"kind\":\"agent\",\"label\":\"copilot\"}}"
```

Use `kind: "agent"` when an agent sends the request.
Use `kind: "human"` only when a human caller sends the request.
Neither value proves who made the decision.
Re-read the plan and check `agreedRevision == revision`.

The agreement and withdrawal routes accept either caller kind.
They do not authorize a person or add a human-identity check.
Only check criteria after verification.
Only close a plan after the approved completion decision.
Closed and abandoned plans reject changes.

## Reconcile errors

Use the shared protocol's error table and uncertain-outcome procedure.
On `412 stale_version`, fetch the plan and reconcile the aggregate version.
On `400 invalid_request`, check both fields and `expectedRevision`.
On `409`, report the plan conflict and stop the blocked action.
Never blindly repeat an ambiguous POST.
