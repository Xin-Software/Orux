# API v1

[Documentation](README.md)

Use `Authorization: Bearer TOKEN` for REST, SSE and the WebSocket upgrade.
The Python CLI reads `ORUX_TOKEN`. Use HTTPS or WSS for remote connections.
A missing or invalid token returns HTTP 401. The operator token gives full management access. [Scoped tokens](grants.md) limit each integration to approved operations and resources.
The live and ready health checks are public. Event ingress independently authenticates the configured source.

The [OpenAPI](openapi.json) and [JSON-RPC envelope](rpc.schema.json) schemas describe the supported requests. See [server administration](administration.md) for setup.

### JSON-RPC

Upgrade GET /v1/ws with Authorization: Bearer TOKEN. The endpoint accepts native clients with no Origin header. Send one JSON-RPC 2.0 text object per message, with a string or numeric id. Call initialize first. Effective request bytes inherit capacity.requestBytes. Explicit activity, model and provider limits may narrow it. inferenceBudget reports calls, cumulativeInput, cumulativeOutput and reuseSettledReservations for each execution tree. Null token budgets impose no cumulative limit. Estimated input tokens can differ from provider usage. Batch, binary frames and client notifications are unsupported. Use [capacity](capacity.md) from initialize for effective byte budgets. HTTP bodies and RPC run/submit and interaction/respond accept up to capacity.transportBytes (capacity.envelopeBytes plus 128 KiB). Other RPC requests allow 64 KiB. Use compact JSON. The Python CLI accepts a dash as the parameters argument to read JSON from standard input. There are four subscriptions per socket, a five-minute receive timeout and a five-second send deadline.

| Method | Parameters | Result |
|---|---|---|
| initialize | {} | Version, feature and capacity information |
| workflow/manage/revise, workflow/manage/compare | [Managed workflow parameters](managed-publication.md) | Approved revision or comparison with authorship and evidence |
| workflow/manage/{action} | Management request, described below | Draft, catalog, validation or publication result |
| brain/status, brain/disable | {} | Configuration and active revision, or the disabled state |
| brain/sources | {} | Current [Explore approvals](explore.md). Operators only. |
| brain/source | id, revision, enabled | Approve or revoke an exact nonpersonal document revision. Returns the current approval list. |
| brain/profiles | {} | [Execution profiles](environments.md#brain-execution-profiles) with availability, account, directory, network, tools and diagnostics |
| brain/profile | profile (`host`, `sandbox` or `none`) | Change the profile for future activations. |
| brain/discovery | Optional offset | [Discovery](discovery.md) configuration, budget availability and up to 32 items. Times use Unix seconds. |
| brain/discovery-install | Optional hourly (0–1000) and intake (agent or automatic) | Install paused. Default to automatic intake on first installation. Preserve existing intake when omitted. |
| brain/discovery-activate | workflow, version, optional hourly | Pin a reviewed compatible revision. Leave processing paused. |
| brain/discovery-control | action, optional id or hourly | Use agent or automatic for intake, pause, resume, budget with hourly, unthrottle, or retry or discard with the item ID. |
| brain/budget | None | [Weekly inference allowance](weekly.md), operating balances, absolute headroom, settled deficits, reservations, held work, uncertainty and reset time |
| brain/charges | Optional cursor | Up to 32 weekly admissions with pinned bounds, prices, reported usage and operator verification |
| brain/verify-usage | attempt, input, output | Record verified provider totals for an uncertain charge. Keep execution uncertainty intact. |
| brain/resources | Optional eventId, itemId, runId, layer and cursor | [Direct execution usage and recall attribution](resources.md) |
| brain/permits | Optional offset | Up to eight permits with workflow, version, environment, revision and expiresAt |
| brain/permit | workflow, version, enabled, optional environment and expiresAt | Grant or revoke [delegation](environments.md#delegate-from-shell). Returns brain, workflow, version, environment, expiresAt and enabled. |
| brain/setup | identity, instructions, model, optional provider, historyLimit, recallLimit, profile (defaults to `none`), discovery (set to `true` to start background learning with the default brain), template (`callable` by default or legacy `sequential`) | [Brain configuration](operations.md#set-up-the-brain) |
| brain/template | optional install (boolean, defaults to false) or capability name | [Coordinator design](brain.md#upgrade-or-roll-back) with pinned library revisions. Set install to true to publish missing dependencies. |
| brain/authority | version, optional grantId | [Bind or clear publication authority](managed-publication.md#let-the-brain-improve-a-procedure) for the active brain version. |
| brain/activate | workflow, version | Active revision and recovery targets |
| brain/restore | target (default, previous or current) | Enabled configuration. Restore retains the effective execution profile and checks its revision. |
| brain/send | conversationId, eventId, text, optional remember | Durable receipt. Reuse the same event ID and payload on retry. |
| brain/history | conversationId, optional eventId, optional operator-only [grantId](grants.md#approve-a-brain-for-beax) | Recent receipts, replies, run IDs and evidence. The conversation excludes internal reconsiderations. |
| brain/reconcile | runId | Recheck current workflow events for existing subscribers. |
| brain/subscribe | runId, conversationId | Subscribe an operator conversation to a [delegated workflow](workflow-invocation.md#delegate-a-workflow). Repeat to reconcile current events. |
| brain/subscriptions | conversationId | Latest 256 delegated executions with status, parent, session and workflow revision |
| brain/contexts | optional offset and limit (1–64, default 64) | Working contexts with objectives, revisions, sizes, cues, recent accesses, intervening activity, pending observations and responsibilities |
| brain/focus | conversationId, contextId, objective | Association for future messages. Replies stay in the original conversation. |
| brain/limits | contexts, detailBytes | Set contexts to zero for byte-only limits. |
| brain/compact | contextId, expectedRevision | Mechanical reduction. This leaves the reflection checkpoint unchanged. |
| brain/context-history | contextId, optional after and archive | Up to 32 original turns in processing order. Pass the last seq as after when more is true. Set archive to true to include retired generations. |
| brain/replace | contextId, expectedRevision, level, summary, events | Replace the cue and checkpoint consecutive unevaluated event IDs in processing order. Use reduced for partial batches. Condensed and retired require all remaining events. |
| brain/consolidate, brain/beliefs, brain/review-belief | [Learning parameters](learning.md) | Evidence, proposed beliefs and review decisions |
| brain/promise, brain/promises, brain/release, brain/evaluate | [Commitment parameters](commitments.md) | Follow-up records and [prediction outcomes](rpc.schema.json#/$defs/PredictionStatus). Use `confirmed` or `contradicted` for `brain/evaluate`. |
| document/define, document/type | [Document definitions](documents.md) | Versioned document schema and index settings |
| document/save, document/migrate, document/read, document/forget | [Document operations](documents.md) | Document revision or removal receipt |
| document/search, document/recall | query, optional semantic, follow, personal and name for search | Matching evidence |
| token/create, token/list, token/current, token/inspect, token/revoke | [Grant parameters](grants.md) | Grant metadata. Creating a command binding returns no credential. |
| execution/list | Optional after, limit, workflow, status | Execution page, newest first |
| execution/detail | executionId | Execution, pinned revision, terminal application outcome, operational case and checkpoint observation |
| execution/occurrences | executionId, optional after, limit | Occurrence page, oldest first |
| execution/occurrence | executionId, occurrenceId | Lifecycle, operational behavior, provenance and owner/background phases |
| execution/value-evidence | executionId, occurrenceId, direction, portId | Availability, logical value, successful contract where defined, operational case |
| execution/models, execution/tools | executionId, optional after, limit | Model attempts or tool admissions, including callable tools |
| execution/model-evidence | executionId, invocationId, direction (request/response) | Bounded optional structured messages and evidence availability |
| execution/tool-evidence | executionId, invocationId | Bounded optional registered-tool result evidence |
| execution/expire-evidence | executionId | Expire optional evidence for a settled execution; rejects active/uncertain state |
| workflow/list, run/list | {} | Bounded collection |
| workflow/default | workflow or {} to clear | Saved preference |
| environment/get | environmentId | Environment metadata and access policy |
| session/start | Optional preferred workflow, environmentId and workspaceId | New independent session |
| session/list | optional archived boolean (default false) | Up to 100 sessions in the selected archive view, newest first. Sessions with executions include latestRun (workflow, state, created). |
| session/rename | sessionId, title | Set the session’s display title (up to 96 characters) |
| session/archive | sessionId, archived | Move the session between active and archived lists. Runs and pins remain accessible. |
| session/get | sessionId | Session preference, resource selection, state revision and optional blockingRunId |
| session/continue | sessionId, runId | Acknowledge the uncertain execution holding the session and release it. Queued work can start immediately. |
| session/children | sessionId | Owned child names, identifiers, environments and closure state |
| session/close-child | sessionId, name | Retire an idle child and return the updated list |
| run/submit | input.value for typed workflows, idempotencyKey, optional workflow, workflowVersion and sessionId | Persisted run or selectionRequired |
| run/get, run/cancel | runId | Current run |
| execution/subscribe | executionId, optional previews | Acknowledgment followed by current and changed record invalidations |
| execution/unsubscribe | executionId | Whether a subscription was removed |
| interaction/list | Optional runId | Current requests, pending first. Each request includes sessionId when its root execution belongs to a session. |
| interaction/get | interactionId | Current decision and revision |
| interaction/respond | interactionId, expectedRevision, response, idempotencyKey | Persisted decision |
| resource/list | {} | Available resource metadata |
| execution/metrics | runId | Execution budget, usage and incompleteness snapshot |
| execution/history | workflow, optional limit (1–32) | Historical outcomes |
| execution/annotate | runId, note | Attributed append-only note |
| usage/get | runId | Calls, reservations, reported tokens and unsettled count |
| run/input | runId | Unsupported checkpoint error. Use interaction/respond for an offered input gate |

Record pages use opaque keyset cursors: `items` and `nextCursor`. Default limit is 50, maximum 100. Cursors are scoped to the execution and record category. REST equivalents are `/v1/executions`, `/v1/executions/{id}`, and its `/occurrences`, `/occurrences/{occurrence}`, `/models`, `/tools` resources. Evidence is retrieved separately at `/occurrences/{occurrence}/evidence/{direction}/{port}`, `/models/{invocation}/evidence/{direction}`, and `/tools/{invocation}/evidence`. POST `/expire-evidence` is a command, not an inspection query.

`execution/changed` carries `{executionId, revision, status}`. Revision advances in the record transaction; it is an invalidation token, not a durable event sequence or a native checkpoint assertion. Every subscription receives current state, including reconnects with no intervening changes. Fetch authoritative records on invalidation. For reconciliation, subscribe first, fetch the current records, then refresh on further invalidations; periodic refresh is safe. No global ordering or exact transient replay is promised.

REST SSE uses GET `/v1/executions/{id}/changes` with `records` and optional `preview` events. It remains open until disconnected. `execution/preview` carries `{executionId, kind, text, provisional:true}`; previews are bounded, non-durable and not used for correctness. The old journal, trace, replay and sequence-cursor endpoints are removed.

Execution and child pages may end early to bound result bytes. Follow nextCursor until null. Run lists and session transcripts mark results above 64 KiB with resultOmitted. Use run/get or execution/detail for the complete result. Transcript previews also mark large inputs and answers. Interaction lists mark responses above 32 KiB with responseOmitted. Use interaction/get for the saved answer.

Evidence availability is one of available, notCaptured, redacted, truncated, expired or unavailable. Missing evidence does not imply missing execution. Requests and responses are independently bounded to 64 KiB; oversized evidence is marked truncated without malformed partial JSON. Working values and mandatory receipts are unaffected. An evidence reference confers no authority. Record completion, native checkpoint observation and settled side effects are distinct facts.

### Example workflows

The table describes bundled example workflows enabled by ORUX_EXAMPLE_WORKFLOWS=1. Installed modules and server-published revisions determine the workflows a caller can actually select.

| Workflow | Inputs and behavior |
|---|---|
| echo | Returns input.prompt deterministically |
| confirm | Choose approve or reject. Approval returns the original prompt |
| text, choice, structured | Reply with a bounded string, draft/review, or an object containing a string answer. The structured workflow returns serialized JSON in result |
| skill | With configured skills, reads the registered skill named by the prompt |
| local | With read-write attachments, supply a JSON string with operation list, read or write. |
| wait-event | Optional. A verified input.available event provides the output |
| delegate | Optional. Creates a task at a configured origin, waits for authoritative status and retrieves the configured result |
| inference, agent | Optional AI host. One low-level call or a MAF tool loop |
| tool-loop | Raw inference proposes service_name, a separate activity validates and executes it, and a final inference receives the matched result |
| routed | Prompt is an encoded object with model, prompt and optional skill. The agent consumes a run-scoped selection |
| parallel-review, chain | Two model configurations join, or a second pinned inference workflow consumes the first result |
| classified | A budgeted classifier selects an approved bundle and Elsa branches between default and review agents |
| composed | Catalogue metadata guides model and skill selection. A scoped agent uses the bundle, then an independent review call assesses its result |
| synthesized-review | Two bounded inference branches join and a third inference consumes their combined results |
| budget-review | An Elsa condition evaluates a remaining-budget observation before inference |
| live-agent | MAF blocks at the service_name tool boundary on exact-operation approval. A host restart invalidates the outstanding continuation |

Decisions use expected revision 1 and a fresh operation key. An identical retry returns the saved response. Conflicting, expired and cancelled decisions return a conflict. Durable gates last up to an hour. Live approval has a 45-second deadline and may retain the execution slot. Any authenticated client can respond, including the client that submitted the workflow.

### Webhooks

POST /v1/events uses ORUX_EVENT_SECRET independently of bearer auth. Include Orux-Timestamp (decimal Unix seconds), Orux-Event-Id (32 hexadecimal UUID characters) and Orux-Signature (hex HMAC-SHA256). Sign UTF-8 timestamp, a period, event ID, another period, then the exact transmitted body bytes. The permitted clock difference is 300 seconds. Header IDs and timestamps must equal the body fields. Retransmit identical bytes within that window.

```json
{"schemaVersion":1,"eventId":"1f3bd1272cd345a294fa78ae1569b460","source":"configured-source","type":"input.available","timestamp":1700000000,"runId":"RUN_ID","payload":{"value":"ready"}}
```

input.available addresses only wait-event workflows. task.changed takes an empty payload and requests an authoritative status poll for an existing delegate run. A callback cannot approve a checkpoint, change an origin, or establish remote completion. Duplicate receipts are idempotent. Reuse of an event ID with different signed content returns 409. Signatures that are invalid or stale return 401.

### External delegation

GET /v1/runs/{id}/external returns the configured contract revision, external identifier and latest observed human-only checkpoint. Remote history completeness is reported explicitly. A human-only checkpoint must be acted on at the external service. A locally submitted interaction response cannot close it.


GET and POST /v1/runs/{id}/metrics read and append a bounded custom metric (name and numeric value). POST /v1/runs/{id}/reconcile inspects existing pinned Elsa state. Ambiguous effects or absent independent evidence return a conflict.

An external contract may offer ordinary input with inputState, respond and checkpointField. POST /v1/runs/{id}/external/input accepts checkpoint, response and idempotencyKey. Orux reads current remote status, rejects a stale or human-only checkpoint, persists the intent and sends a conditional write with If-Match and a stable key. Configure this operation only for a service that enforces both preconditions. A 202 receipt signifies acceptance of the write. The run remains suspended until authoritative completion.

The source name defaults to configured-source and can be set using ORUX_EVENT_SOURCE. ORUX_PREVIOUS_EVENT_SECRET enables key rotation overlap. Event IDs are scoped by source. Use ORUX_PROFILES for registered model, skill and instruction bundles. Use the authorised history, trace and metrics endpoints for bounded execution inspection.

A source configured with ORUX_EVENT_TOKEN can submit the same envelope to POST /v1/events using its bearer token, Orux-Event-Id and Orux-Timestamp. The freshness, source binding and deduplication rules apply to both transports. Send exactly one of Authorization and Orux-Signature. The API token has no source authority.

Dynamic model and resource selections are typed activity bindings, bounded by configured resources and effective execution authority. Invalid selections fail validation or execution; they do not silently fall back to a different resource.

Human activities use native Elsa bookmarks with typed, persisted prompts and response contracts. Restart preserves the original prompt, activity occurrence and response type. Publish the editable definition in `examples/workflows/approve-request.json` through the workflow management API; the server produces the pinned native execution definition.

Request upstream cancellation at POST /v1/runs/{id}/external/cancel with an idempotencyKey if the endpoint configuration declares cancel and cancelledState. A 202 acknowledges the request. Polling must observe the configured cancelledState before the run ends as cancelled. An ambiguous write is recorded and never silently retried. The normal run cancellation endpoint controls the local execution.

Provider connections and model identifiers are configured on Agent and Inference activities. Session creation accepts workflow and workspace selection; it does not accept a model override. Provider credentials remain on the server.

Declare each variable's schema and run/session scope in workflow data. Set Variable selects that declaration and validates every assignment. Missing, null and default values remain distinct; reading an uninitialised required value fails. Session defaults apply only to missing values. Quiet suspension and successful completion publish eligible changes. Nested invocations receive isolated views unless assigned an independent child session.

Pass the current session/get blockingRunId as runId to session/continue.
The server checks the session owner and current holder in one transaction.
It rejects stale acknowledgements and active workers or child executions.
The response contains the original uncertain run with checkout.held set to false.
The command neither settles unknown usage nor publishes pending session changes.

session/transcript accepts sessionId and returns the most recent 16 turns in chronological order. Each turn contains runId, prompt, result, state, reason and up to 32 tool/interaction activity labels.
Each turn also includes up to 32 recent shellCalls in chronological order.
Each call identifies its invocation, status and evidence availability.
Captured shell evidence includes the command and bounded process output or a failure reason.
Older calls can lack the command.
Disabled or expired evidence leaves the command and output unavailable.

session/attach accepts sessionId, name and text for a workspace-agent session. Attachments are bounded to 32 files and 8 KiB per file; identical content can be submitted again. The operator can access all session data.

### Operator memory

The `operator-memory` capability enables these JSON-RPC methods.
The operator can read and change notes.
A scoped token can read a note only with an explicit `memory/search` grant for its source run.
Each execution can have one note. The execution ID identifies the source.

| Method | Parameters | Result |
|---|---|---|
| `memory/save` | `runId`, `expectedRevision`, nonblank `text` up to 2048 UTF-16 units | The server returns `runId` and the new `revision`. |
| `memory/search` | Optional `runId`, literal phrase `query` up to 256 UTF-16 units and nonnegative `offset` | The server returns up to 25 `items` and a `nextOffset` when more results exist. |
| `memory/forget` | `runId` and `expectedRevision` | The server removes all note revisions and returns `runId` and the new `revision`. |

Each item includes `runId`, `sessionId`, `revision`, `text` and the UTC revision timestamp `created`.
SQLite FTS5 matches sequences of words. Empty queries list recent revisions first.
Use the current `memoryRevision` from `session/transcript` when saving a note.
The first save expects zero. Forgetting advances the revision to prevent stale writes.
A stale edit returns `memory_conflict`. Refresh the source before editing again.
Forgetting leaves transcripts, execution records and existing backups intact.

### Workflow management

Call `workflow/manage/{action}` over JSON-RPC or POST the same JSON parameters to `/v1/workflows/manage/{action}`. The workflow catalog contains published definitions. Drafts, test sessions and revision history belong to the service.

| Action | Parameters | Result |
|---|---|---|
| list | Empty object | Workflow IDs, file diagnostics, block descriptors, model profiles and tools |
| get | id | Published revision and editable design, current draft and history; legacy definitions include their source |
| save | id, revision, published, design | Persisted draft with a new revision; use revision 0 for a new draft |
| check | id, revision, published | Validation errors; an empty array means the graph is valid |
| try | id, revision, published, optional workspaceId | Test session pinned to this draft snapshot |
| publish, unpublish | id, revision, published | Publish the reviewed draft, or remove the current published file while retaining the draft |
| revision | id, version | Native published definition and its editable projection when available |
| discard | id, revision, published | Discard the draft |
| rebase | id, revision, published | Acknowledge a comparison with a changed publication and update the draft base |

The `published` parameter holds the expected published content revision, or null when the workflow is unpublished. An unexpected draft revision or published base returns a conflict. Duplication saves a copy under a new ID. Restoration saves the projection of a selected revision as a draft. The entry descriptor is returned with workflow and session metadata. Use `run/submit` for all entry kinds, including Confirmation. Supply `input.value` for typed inputs and `input.prompt` for untyped text or choice labels. Omit `input` when the entry requires no input. Subsequent human requests use the normal interaction API. A graph can have several pending requests per run; consume them in queue order.

Servers advertising `per-tool-workflow-bindings` support per-revision argument ownership. The authoring catalogue exposes each callable’s resolved logical `inputSchema` alongside its input and output descriptors. A typed Agent or Inference row accepts `toolArguments`, a map from selected revision-qualified tool identifiers to maps of property names and typed bindings. The server checks these bindings at publication. Existing single-callable rows can retain `boundArguments`. The Inference publication check also verifies that every selectable callable output fits the declared response contract.

## Callable workflow runs

RPC `execution/children` takes `executionId` and optional `after`/`limit`. REST provides `GET /v1/executions/{id}/children`. Both return bounded `items`/`nextCursor` pages of immediate invocation edges in admission order, including parent, root, child, visit, key, binding, state and output. Use the child run ID with the existing inspection and cancellation operations. The run-scoped interaction list includes descendant requests. Usage includes the subtree by default. Set RPC `inclusive` or the REST usage query parameter `inclusive` to false for direct usage. See the [callable workflow guide](workflow-invocation.md).

Named connections appear as granted `provider` resources. `models/list` takes a `provider` connection name. REST provides `GET /v1/models/{provider}?refresh=true` for explicit refresh. Both return the connection name, status and model list. A successful empty list or incomplete capability metadata permits manual model entry.

When `initialize.features` contains `execution-topology`, call `execution/topology` with a `runId` to inspect the pinned revision's entry, activities and named route destinations. The result contains `workflowVersion` and `design`. Native definitions without an authoring projection return a null design. This read operation omits activity configuration, prompts, route values and resource grants.

Servers advertising `model-evidence` expose separate bounded request and response evidence associated with mandatory attempts. Known credentials are redacted before storage. Transport headers, opaque provider metadata and hidden reasoning are excluded. Disabling or expiring evidence does not affect attempt correlation, accounting or conversation state.


### Registered tools and workspaces

Negotiate registered-tools, session-workspaces and tool-artifacts independently. tool/list returns the instance's available functions as resources with versioned descriptors, input/output schemas, implementation and policy metadata. Its id is the selection binding, including the callable workflow revision where applicable. workflow/manage/list includes toolDescriptors for authoring.

Pass an empty workflow string to session/start to defer selection. Omit workflow to use the server default.

session/start accepts an authorised workspaceId or an environmentId with an optional matching workspaceId. Pass workflow with sessionId to run/submit to choose another authorised workflow. Each run pins its revision at admission. See [execution environments](environments.md) for checkout and runtime inspection. The session records that selection and its revision. The workflow/manage/tool-test-session method creates a pinned session for a tool. You can supply an environmentId or workspaceId for that session. Submit the tool argument object as input.value using ordinary run/submit with a fresh idempotency key. The same action is available at POST /v1/workflows/manage/tool-test-session. Tool tests can produce real side effects.

execution/artifacts takes runId. execution/artifact takes runId, artifactId and an optional zero-based character offset; each page contains up to 4,096 characters. Use execution/subscribe to invalidate inspection views; query occurrences, tools, model invocations, interactions and artefacts directly.


With assistant-previews negotiated, execution/subscribe accepts previews=true. Transient execution/preview notifications carry executionId, kind (assistant.preview or process.preview), text and provisional=true. Process previews include invocationId to identify the shell call. The HTTP execution stream emits the same payload as a preview event without an SSE id. Replace the preceding preview and do not treat previews as record revisions. Consumers must use the terminal snapshot for the authoritative result.

See [Typed workflows and shared contracts](typed-workflows.md) for type catalogue administration, value semantics and editable examples.

Execution record refinement semantics:

- A revision invalidates the execution's public projection. Child status and terminal result changes invalidate the child and its immediate parent (including callable-tool inspection). Interaction changes and usage reservation/settlement invalidate ancestors because interaction queries and inclusive usage expose descendants. Ordinary child occurrences, checkpoint observations and optional evidence do not invalidate unrelated ancestors. Each affected execution advances once per committed transaction; rollback advances none.
- `nativeCheckpointObservedAt` is the latest **observed successful** native checkpoint, not a watermark for `record_revision`. An occurrence may describe later work whose native save failed. Persisted observations, native working-state durability, settled operation receipts, consumed results, and committed terminal outcomes are separate facts. A timestamp never authorizes replay of an unsettled or uncertain operation.
- Occurrence `provenance` uses explicit nullable fields: `origin`, `contributions`, `recovery`, `cancellationRequest`, `cancellationSettlement`, and `compaction`. Contributions contain stable input IDs, operational cases and evidence references. Cancellation request metadata may include a stable Race winner. `phases` contains nullable `dispatch`, `background`, and `delivery` observations (`status`, `observedAt`, `durationMs`). These are observations of one occurrence, not separately admitted operations. `modelBinding` exposes the observed effective configuration; only provider-specific options remain extensible structured data. Schemas are in OpenAPI and the RPC schema definitions.

Model reservation also invalidates executions sharing the root call budget: `execution/metrics.remainingCalls` exposes that shared budget on descendants and siblings. Settlement invalidates ancestors for inclusive usage; optional model evidence remains local. This is projection-specific invalidation, not general ancestor or tree propagation.

### Management skill and development checkpoints

The built-in `orux` skill explains discovery, scoped access, supervision and safe retries.
A configured skill named `orux` takes precedence.
Assigning the skill gives guidance only. The workflow still needs its own permissions.

The Python client supports two local commands in addition to the RPC methods above.
Run them in a trusted Git checkout with a configured `origin`.
The client reads Git state locally. It stores the evidence through the [document API](documents.md).
Use the operator connection outside workflow environments.

| Client command | JSON parameters | Result |
|---|---|---|
| `checkpoint/save` | `runId`, `branch` | A new document with the remote commit, local HEAD, dirty flag and known gap |
| `checkpoint/check` | `id` from the document | The recorded commit, current checkout and remote state, match status and outstanding gap |

Save a checkpoint after pushing the task branch.
Keep the document ID with the task.
Check the document from the replacement checkout after cloning the branch.
A match requires a clean checkout and the same local, remote and recorded commit.
The gap flag preserves evidence of unpushed or uncommitted work at save time.
A checkpoint cannot detect later edits in a lost checkout.
Orux trusts the reporting client. Verify delivery separately.


### Review a supplied callable

Use `brain/template` with `{"capability":"attend"}` to preview the supplied design without editing a workflow.
Use `interest`, `budget` or `discovery` to inspect those templates. Omit `install` when requesting a capability.
Review local edits before saving. Use the normal draft revision, check and publish operations.

### Read operating pressure

`brain/budget` returns `operatingTokens`, `operatingRemainingTokens`, `operatingGbp` and `operatingRemainingGbp`.
The `tokens` and `gbp` fields always describe absolute ceilings.
`overdrawnTokens` and `overdrawnGbp` measure settled excess.
`uncertainTokensHeld` and `uncertainGbpHeld` are subsets of reserved amounts.
`held` reports queued stimuli, executions and reviews at risk. Reviews count towards stimuli.
Use `brain/discovery` for the separate pending queue.
Each `brain/charges` row includes the trusted stimulus when available.
The period fields record the latest operating terms used for an admission during that week.
Group charges by attempt and period. Count synchronous descendants only once.
