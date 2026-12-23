# Account for brain work

[Discovery controls](discovery-ui.md) show operator diagnostics for both layers.
The [weekly policy](weekly.md) supplies installation totals in `weekly`.
The model receives no usage log in its ordinary prompt.
Use the operator connection for this [JSON-RPC](api.md) request.

```json
{"jsonrpc":"2.0","id":"cost","method":"brain/resources","params":{"eventId":"publish-42"}}
```

All filters are optional. Combine them to narrow the result.

| Parameter | Scope |
| --- | --- |
| `eventId` | The original stimulus and Discovery items that include it, even after grouping. |
| `layer` | Either `foreground` or `discovery`. |
| `itemId` | All attempts for one Discovery item, including child executions. |
| `runId` | One execution only. |
| `cursor` | Copy the previous response cursor. Keep the same filters. |

The result includes the agent identity, `hourlyRequests`, `items` and `cursor`.
Each page contains at most four executions, newest admissions first.
A null cursor ends the listing. Refresh the first page to see new admissions.
An active execution can change while you read the next page.
Recheck its final state before reconciling the totals.

## Read the ledger

Each item contains `execution` and `usage`.
The execution identifies its origin, layer, queue item, root run, parent and workflow revision.
It also reports the state, timestamps, environment and pinned environment revision.
The interval from creation to the last update includes waits.
Intervals overlap across parent and child runs.

The usage covers only this execution.
Sum each distinct run once for the objective or investigation you select.
A callable workflow counts as a tool invocation on the parent.
Its inference counts against the child execution.
A direct workflow call without a model tool has its own execution but adds no tool call.
Several observations can contribute to one conclusion without multiplying its resource charges.

- `totals.calls` counts admitted requests, including failed and interrupted attempts.
  Each new reservation adds a request. Replaying settlement changes no totals.
- `totals.reportedInput` and `totals.reportedOutput` sum known token counts.
  `unsettled` flags incomplete or inconsistent accounting. A missing count can leave a partial total.
- `attempts` identifies the activity, occurrence, provider, model, attempt, status and finish reason.
  The first page includes up to 64 attempts. Read `totals.calls` for the full count.
  Supply `usage.attemptCursor` as `after` to `execution/models` with the same `executionId`.
  Continue with each `nextCursor` until null.
  The server measures `durationMs`. Providers report token counts. Offline fixtures supply synthetic counts.
  Reservations can use estimated input or fixed limits. They do not measure consumption.
  A null measurement means unavailable. Older installations can lack model bindings and elapsed times.
- `toolCalls` counts registered tool records and admitted callable tools.
  Inspect [execution records](api.md) for individual receipts and uncertain effects.
- `cost` and `currency` are null. Current inference adapters supply no monetary amounts.
  A lost acknowledgement can leave billing unknown.
- `recalls` lists each explicit search, including an empty result.
  Each receipt identifies the activity visit, source IDs and revisions.
  Its `requests` list identifies prompts with both the matching invocation and result digest.
  `ambiguousRequests` identifies digest matches without invocation identity.
  Older digest-only receipts cannot recover missing identities.
  Compare these IDs with `attempts[].id` across the execution tree.
  A command proposed alongside recall cannot use its result in that request.

Orux records source references and a digest independently of optional transcript capture.
Changed or summarised material cannot establish an exact match.
A match establishes prompt inclusion. It cannot establish that the agent applied a lesson.
Previous installations cannot recover omitted attribution from before this upgrade.

## Bound background work

Discovery defaults to 24 model requests in a rolling hour.
The operator can set the limit from zero to 1,000 or remove the hourly limit.
Zero prevents further background requests. Existing requests can finish.
The limit applies to nested calls and retries. It survives restart.
Orux checks capacity before admission and again when reserving each model request.
The normal execution limits also apply. A rejected reservation consumes no request.
Pending work can resume when earlier charges leave the window or the operator raises the limit.

Orux reserves the polling worker for foreground execution on multi-worker deployments.
With one configured worker, installing Discovery enables one additional worker restricted to Discovery runs.
Ordinary workflows retain their existing concurrency. The layers share host and provider resources.
A provider with a single connection or a shared rate limit can still delay requests.

## Inspect current work

Both agent layers can call **Progress** without arguments.
The call returns a snapshot for the authenticated activation. It omits the shared allowance.
It cannot select another run. Integration messages cannot use it.
Operators can explicitly add **Budget** in the designer for the same snapshot with shared allowance details.

| Field | Reading |
| --- | --- |
| `observedAt`, `secondsToReset` | Both tools supply UTC time. Only Budget reports the time until a weekly reset. |
| `progress` | The ledger supplies the current objective, environment, run, elapsed seconds, usage and execution limits. |
| `progress.commands` | The eight latest local Shell receipts show call IDs, times, status and available exit codes. |
| `progress.children` | The eight latest direct workflow calls show execution IDs and live states. |
| `progress.context` | The latest request shows estimated input and remaining tokens before generation. A missing window leaves remaining tokens unknown. |
| `pressure` | SQLite reports queue counts, pending obligations, the earliest timed review and database page usage. |
| `runtime` | .NET reports available processor count and its last memory load sample. Sample age can be unknown. |

The memory signal concerns the runtime and its operating system. It cannot establish free memory inside a command sandbox.
The database page ceiling does not measure free filesystem space.
A high memory sample can add a short cue during orientation. This never schedules inference or denies work.
Use **Investigate** with an authorised event and call ID for earlier evidence.
Use the operator resource listing for detailed charge history. Avoid adding overlapping objective totals.

With an operating allowance, identical failed calls produce a warning. The model can still investigate or change approach.
Strict-only policies keep their previous tool cutoff. Operator restrictions continue to bind both policies.

## Compare model input and cache usage

Read individual attempts through `execution/models` or the attempts in `brain/resources`.
The following fields can be absent for older records and unsupported providers.

- `cachedTokens` counts reported cache reads. `cacheWrites.total` counts writes.
  Optional `short` and `extended` counts split those writes into 30-minute and 12-hour lifetimes.
- `ordinaryInputTokens` subtracts reads and writes from input. It requires all three counts.
  Never add reads or writes to total input. A missing write count differs from a reported zero.
- `priceVersion` identifies the optional weekly tariff. These diagnostics leave policy enforcement unchanged.
- `prefixComparison` compares consecutive reservations in the same run, model and provider.
  It reports the previous attempt, first changed section and matching complete parts in JSON bytes.
  Orux compares tool definitions first, then instructions and message content.
  The comparison starts fresh after restart or intervening work. It excludes provider rendering and hidden tokens.
  Only the latest sample remains in memory. The database stores counts and section names without prompt fingerprints.

For the supplied [section policy](brain.md#set-a-preferred-input-size), inspect `sections` on each attempt.

- `managerRevision` identifies the pinned manager. The execution identifies the owning workflow revision.
- `preferred` and `ceiling` give the input preference and the hard token limit after output reservation when known.
  Byte limits still apply. `fixedTokens` covers instructions and declarations.
- `before` and `after` contain estimates by section. Add `fixedTokens` once to either set.
- `sources.firstTurn` and `turnCount` locate the selected range within this activation's original recent array.
  The model receives the retained event IDs. `releasedFields` lists omitted cue fields.
- `omittedBatches` counts omitted tool batches. `sources.skippedRecall` counts the memory-only subset.
  Count from the oldest batch of each kind in the checkpoint. Retained messages keep their original call IDs.

Offsets apply to that checkpoint only. They cannot reconstruct deleted content.
A changed tool grant or schema can change the tools prefix. Revised instructions can change identity.
The comparison identifies a changed boundary. It cannot determine why the underlying configuration changed.

Orux reads cache write counts from non-streaming Responses and Chat Completions replies when available.
Other responses can lack write details. Use provider-reported reads to measure cache use.
For a token hit rate, divide total reported reads by corresponding total input. Report missing samples separately.

### OpenAI conversation state

OpenAI model profiles and named connections to `https://api.openai.com/v1/` use the Responses API.
Orux sends `store: false` and rebuilds each request from local context.
It keeps tool call identifiers and results together. It does not rely on a remote conversation or previous response ID.
Orux excludes reasoning items from local history, including encrypted reasoning.
A rejected tool call can still incur provider charges. Check the finish reason and the reported usage together.
Custom base URLs and Ollama retain Chat Completions compatibility.

A profile can set `ReasoningEffort` to `none`, `low`, `medium` or `high` when the model supports it.
An explicit workflow setting takes precedence. Otherwise, omit the setting to use the provider default.
Use `ChatSimulator` only with a loopback `SimulatorPort` for old Chat Completions fixtures.

The change of protocol changes the binding revision. Finish active work before upgrading.
Start a fresh session for work pinned to the previous adapter. Check receipts before repeating any external action.

### Trial stable cache boundaries

The default policy leaves cache placement to the provider.
To trial stable boundaries, set `"CacheBreakpoints": true` in a model profile in `ORUX_MODEL_PROFILES`.
The trial supports the OpenAI Responses adapter with `gpt-6-luna` and `gpt-6-sol`.
Other models and providers keep their usual request format. Named connections do not use this profile setting.

Orux marks the end of the opening instructions and the first user message when later messages follow it.
The adapter marks only plain text. It leaves automatic placement enabled for the rolling endpoint.
It omits explicit marks if the new payload would exceed the request byte limit.
The marks stay outside stored context. They cannot grant access or restore content removed by the context manager.

Use a separate profile for comparisons. Changing this setting can change the model revision.
Keep the model, reasoning settings, tools and work identical within each pair.
Compare provider reads, writes, ordinary input, output and outcomes before adopting the trial.
A fresh Orux process does not guarantee a cold provider cache.
See the [provider cache guide](https://developers.openai.com/api/docs/guides/prompt-caching).
