# Scoped management tokens

The existing operator bearer keeps full access. Store it outside workflow environments.
Use a separate bearer for each integration. Send it in the HTTP Authorization header with the Bearer scheme.
Use the same header for the WebSocket handshake. Use a protected transport.

## Issue a reporting token

Connect as the operator and call `initialize`. Call `token/create` with parameters like these.
Replace the example expiry with a short future Unix timestamp in seconds.
Replace the resource with the approved run identifier.

```json
{
  "expiresAt": 1800000000,
  "scopes": [
    {"operation": "run/get", "resource": "65147f47007d493cbe2c02355cc71675"}
  ]
}
```

The result contains `grant` metadata and the new `token`. Only this response contains the bearer.
Keep the grant ID for revocation. The ledger stores a digest for authentication.

## Select permissions

Specify up to 32 exact operation and resource pairs. Wildcards have no special meaning.

| Operation | Resource | REST equivalent |
| --- | --- | --- |
| `environment/get` | Environment ID | None |
| `memory/search` | Source run ID | None |
| `brain/subscriptions` | Operator conversation ID | None |
| `run/get` | Run ID | GET /v1/runs/{id} |
| `run/cancel` | Run ID | POST /v1/runs/{id}/cancel |
| `usage/get` | Run ID | GET /v1/runs/{id}/usage |
| `session/get` | Session ID | GET /v1/sessions/{id} |
| `run/submit` | Published workflow version | POST /v1/runs |
| `brain/send` | Conversation ID | None |
| `brain/reconcile` | Delegated run ID | None |
| `brain/history` | Conversation ID | None |
| `workflow/manage/create` | Unused workflow ID for a [brain proposal](managed-publication.md). This scope grants no direct RPC. | None |
| `workflow/manage/revise` | Workflow ID | None |

A run response can include the result. Cancellation also returns a run response.
Usage includes descendant costs by default. Session details can contain conversation data.
Use `memory/search` only when the integration needs the note for that exact run.
An approved subscription query exposes the delegated execution IDs and states for one operator conversation.
It cannot add recipients or read messages.
The host denies other operations, including live event subscriptions and human approvals.
See [managed publication](managed-publication.md) for workflow revision permissions.

For submission grants, supply `maxInputs` from 1 through 1000.
Each new accepted submission consumes one input from the grant and each ancestor.
Retries with identical keys and content consume no additional inputs.
The normal host limits still apply to each run.

Each integration grant can have 16 pending messages across its conversations.
A repeated event ID returns the existing receipt when its content matches.
Submitting the same pending text under another ID in that conversation returns `duplicate_pending_message`.
A full grant queue returns `integration_backpressure`. Both rejections preserve the grant's remaining input count.
The scheduler gives operator messages and timed reviews priority over integration messages.
A message claiming urgency cannot change its authenticated class.

For `run/submit`, specify the workflow and exact workflowVersion in every request.
Only sessionless callable workflows with no grants and only Workflow Input and Return activities qualify.
Scoped submissions cannot invoke other workflows, run tools or change environments.

## Approve a brain for Beax

Review the active workflow and its model settings before issuing a token.
Each accepted message can incur inference costs.
Copy the active `version` from `brain/status` into `brainVersion`.
Use the exact conversation ID for both permissions.
For a custom revision, the operator must also set `approveCustomBrain` to true.
Omit that field for the installed default.

Call `token/create` with parameters like these. Replace the version and expiry before use.

```json
{
  "expiresAt": 1800000000,
  "brainVersion": "local-replace-with-active-version",
  "approveCustomBrain": true,
  "maxInputs": 20,
  "scopes": [
    {"operation": "brain/send", "resource": "builds"},
    {"operation": "brain/history", "resource": "builds"}
  ]
}
```

Orux checks synchronous workflows and model tools recursively.
Integration workflows cannot delegate, share session variables, access personal records, learn or publish.
The standard recall step returns only handled turns from that grant and conversation.
The standard reflection branch remains inactive. Orux rejects a direct replacement.
Review any literal information in the design before granting access.

Each grant has a separate event and conversation namespace.
Orux reserves the input allowance on acceptance and checks authority again before dispatch.
A revision change, expiry or revocation before dispatch leaves a failed receipt.
Orux retains the original charge. An identical retry returns that receipt while the grant remains valid.
Approve a new grant separately for each new revision. Previous grants never acquire that approval.
Children can inherit approval for the same revision within the parent scope.

Call `brain/history` with `conversationId` and optional `eventId` to inspect a specific receipt.
An operator can also supply the original `grantId` after expiry or revocation.
The integration cannot specify another grant.

## Inspect or revoke a grant

Call `token/current` with an empty object to inspect the caller.
Call `token/list` with an empty object to list visible grants.
Use `token/inspect` with the grant ID in the `id` field to inspect one grant.
The operator sees all grants. Other callers see themselves and their descendants.

Only grants with `canIssue` set to true can issue children.
Children inherit restrictions on scope, expiry, version and shared input limits.
The maximum chain contains eight grants.

Call `token/revoke` with the grant ID in the `id` field.
Revocation covers every descendant. It survives restarts and applies to subsequent requests on existing connections.
The host rechecks queued work and provider admission. An external request already in progress can finish.
The ledger records successful authorizations, issuance and revocation in `grant_audit`.
It records denied scoped RPC requests without copying rejected resource values or unknown method names.

## Approve read access for Shell

Use the operator connection to call `token/create` with a `command` binding.
Specify an existing workflow version and an MXC environment. Replace the example identifiers and expiry.

```json
{
  "expiresAt": 1800000000,
  "command": {"workflowVersion": "approved-version", "environmentId": "dev"},
  "scopes": [{"operation": "usage/get", "resource": "65147f47007d493cbe2c02355cc71675"}]
}
```

The service records the approval against the current environment revision. It returns grant metadata without a usable bearer.
Only one active approval can cover each version and environment revision. Revoke it before replacing it.
Choose exact resources for `run/get`, `usage/get` or `session/get`. Omit `canIssue`, `maxInputs` and `brainVersion`.

Every Shell command in a matching operator root run receives a separate `ORUX_TOKEN`.
Scoped submissions, child runs and registered programs receive no command token.
The service revokes each token when the command ends. Tokens expire after 60 seconds or at approval expiry, whichever comes first.
Revoking the approval also revokes active tokens. A command can continue after revocation.

Only approve trusted workflows and environments. Any process in the command can copy or transform the token.
Orux masks literal token values in previews and output. Masking cannot prevent deliberate disclosure.
The binding does not change network access. The service must already be reachable from the sandbox.
