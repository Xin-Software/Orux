# Change how the agent thinks

The [default brain](../src/Orux.Hosting/DefaultBrain.json) is a workflow.
The operator can change each step, use different models or replace the whole workflow.
Fresh installations use graph memory without additional configuration.

## Continue a discussion

Open **Brain** to return to the operator conversation.
Use **New conversation** for a separate thread.
The default thread ID is `operator`. Operators with shared access see the same discussion.

The coordinator reads complete exchanges from this conversation in chronological order.
Each exchange starts with the user message and ends with the assistant reply.
Orux keeps only this pair in later conversation history. The memory graph retains the investigation.
Orux masks registered secrets before storage. Disabling evidence capture prevents new tool history records.
Historical calls never start another execution.
Older exchanges without saved calls retain their original messages.
Direct reads include the saved call arguments. Orux does not index those arguments or copy retrieved memories into later reads.
The coordinator sends the original user text without labels or an operational wrapper.
Orux keeps routing information and exchange IDs internally.
A new user turn retains settled dialogue and omits earlier tool calls and results.
Use memory tools to recover earlier local tool evidence.
On resumption, Orux supplies separate evidence about interrupted work.
Live tool calls and results keep their original roles.
Instructions, available tools and response space reduce the budget for conversation.
Orux keeps all tool calls and results in the current turn while the request fits.
If the request exceeds the token preference or byte limit, Orux reduces the oldest batches first.
It keeps each call and its arguments in place. It replaces recorded results with IDs and short outcomes.
For example, `m4/c1 no matches` identifies the first call in exchange m4.
Orux stops reducing batches when the request fits. It always keeps the latest batch in full.
With evidence capture disabled, Orux cannot link to those results and keeps them while space permits.
A hard limit can remove whole older batches. A range identifies omitted recorded calls.
Task changes and pauses preserve earlier exchanges that still fit.

Orux reserves an exchange ID before the first model request.
Only the active run can retrieve its completed calls until the exchange finishes.
Use `{"ids":["m4/c1"]}` with `read_memory` for the first recorded call and result in `m4`.
Combine up to four memory and call IDs in one read. Call numbers start at one.

The latest summary contains continuity information and its own memory ID.
Use `memory_tree` to follow links to the previous summary and the original exchanges.
If Orux cannot summarise displaced exchanges, it lists up to eight recent IDs for recovery.
The default coordinator uses visible evidence first.
For missing details, it can pass up to four known IDs directly to `read_memory`.
For example, `{"ids":["m4"]}` requests the memory at `m4`.
Orux returns complete content when it fits the tool and request byte budgets.
Each document has a `nextCursor`. A null value marks the end of its content.
For another page, pass that value as `cursor` with only that document's ID.
Restart the read if the memory revision changes.
Use `memory_tree` for more relationships when `linksTruncated` is true.
Discovery uses the same pagination with `recall` and `open:ID`.

Orux links an exchange to each memory that supplied content to the model during that exchange.
One page establishes this link. Search results alone do not.
A complete read requires all content from one revision across prompts in the same run.
Each explicit read returns the requested evidence again, subject to access and page limits.

The coordinator uses `search_memory` to find evidence across conversations when it lacks the ID.
The agent supplies a [SQLite FTS5 expression](https://www.sqlite.org/fts5.html#full_text_query_syntax).
Spaces between words mean AND. Use uppercase operators and explicit operators beside parentheses.
Each match must satisfy the expression within one memory.
Search covers the full eligible message, reply and recorded local tool results.

| Query | Result |
|---|---|
| `Ibis AND (ring OR deployment)` | Ibis and either term |
| `(Birch OR Northwind) AND "escalation owner"` | Either project and the exact phrase |
| `Ibis NOT Finch` | Ibis without Finch |
| `title:deploy*` | A title with a word that starts with deploy |
| `NEAR(Ibis ring, 3)` | Both terms with at most three intervening tokens |

Use `title:`, `description:` or `content:` to restrict a match to one field.
Quote punctuation and literal operators. Double an embedded double quote inside a phrase.
Keep queries within 1,024 characters and 16 nested groups. Do not include NUL.
Correct an `invalid_fts5_query` using the returned hint. Orux does not broaden failed searches.
For another page, pass `nextCursor` as `cursor` with the same query.
Automatic keyword searches retain their existing behaviour.

It can manage tasks with `task` and check progress with `progress`.
Execution profiles can add operational tools.

Orux automatically records eligible operator exchanges in the memory graph.
Memory searches return up to three results per page.
This works even when Discovery is off.
The default coordinator no longer offers `remember`. Existing published workflows keep their tools until you activate a new revision.
Explicit routes restrict dialogue to the selected route.

### View related memories

Use `memory_tree` to inspect summaries around a known ID without opening each memory.
For example, this request follows links up to two steps from `m4`.

```json
{"id":"m4","maxDepth":2}
```

The root has depth zero. Choose a maximum depth from zero to four.
Orux follows visible links in both directions and lists nearer memories first.
The JSON `nodes` array gives each memory's ID, title, description, depth and parent ID.
Each child includes the relationship label, kind and direction relative to its parent.
An `in` link points from the child to the parent.
When paths overlap, the first shortest path determines the parent. Each memory appears once.

The tool limits pages by encoded size. It has no fixed memory count.
If `nextCursor` has a value, repeat the same request with that value in `cursor`.
The graph can change between calls.
Use any returned ID directly with `read_memory` for details.
Viewing a summary does not count as reading the full memory.

## Edit the strategies

[Brain setup](operations.md#set-up-the-brain) supplies one editable brain.
Setup publishes the coordinator and its [library](../src/Orux.Hosting/Cognition).
Open **Workflow and recovery** and select **Open workflow designer** to customise the coordinator.
Use a model that supports function calls.
Allow the workflow IDs that use each model alias.
Each inference workflow receives the configured provider grant and any required model alias grant.

![The setup form shows the background learning option and execution profile.](images/brain-setup.png)

**Orient** prepares the current message and recent exchanges for operator requests.
It includes recovery addresses for displaced exchanges and resumption evidence when available.
Orux uses the route to select history. The model receives no routing envelope.
**Reason and act** can request tools repeatedly or reply immediately.
**Settle** checks the response. The inbox commits the result to the original conversation.
Changing the execution profile leaves these steps intact.
### Manage inference context

Both the coordinator and Discovery use **Custom Agent** for **Reason and act**.
**Prepare context** builds the reasoning input. Edit that activity to change the initial instructions or input.
The agent appends its responses and tool results to this Context.
The **Context management workflow** receives it before the first model request and again after each tool batch.
Its output replaces the working Context. There is no second conversation history.
Orux rebuilds the next request from committed exchanges.

Both layers pin a revision of [Manage context](../src/Orux.Hosting/Cognition/manage-context.json).
The supplied workflow returns its input unchanged. Orux handles this direct connection inline.
It adds no model request, child execution or tool charge.
Under capacity pressure, Orux can omit older complete exchanges from the request or checkpoint.
A single oversized exchange can still exceed capacity.

### Set a preferred input size

On **Reason and act**, expand **Context size**. Enable context size preferences for the supplied manager.
Set a token count or a whole percentage of the model window. Leave both blank to inherit the model setting.
Publish and activate the parent workflow. Discovery can use a different preference.

For a model default, add this property to the model profile in `ORUX_MODEL_PROFILES`.

```json
{
  "Sections": {
    "preferredPercent": 25
  }
}
```

Use `preferredTokens` instead for an absolute preference. A percentage requires a known window.
By default, Orux starts compaction at 80% of a known model window.
Unknown windows use applicable hard limits unless you set an absolute preference.
A workflow can override the model preference.

New templates set `contextWorkflow.sections` to `{}` to inherit preferences.
Changing a model profile changes its revision. Review affected workflow pins before adoption.

Orux counts instructions, tools and conversation against one input budget.
When local conversation exceeds the token preference, Orux targets half that size.
If the byte limit triggers first, Orux targets half the current estimated input tokens.
If the request still exceeds that target, the same model summarises the oldest complete exchanges.
This extra request uses the execution budget and has no tools.
It combines the previous summary with the newly displaced exchanges.
Orux stores each summary as a protected graph memory. Discovery can remain off.
Each summary links only to the newly compacted exchanges and the previous summary.
Orux follows these links to check access and recover earlier exchanges.
A hidden source also hides dependent summaries.
Orux preserves the newest conversation exchange at the preferred size. A hard limit can remove that exchange.
The current request and latest tool batch can exceed the preference.
Orux rejects input that still exceeds a hard limit after reduction and output reservation.
Selection leaves stored dialogue unchanged. Use [memory search](#continue-a-discussion) for older turns.
See [request diagnostics](resources.md#compare-model-input-and-cache-usage).

### Replace the context manager

To change the policy, open `manage-context` in **Workflows**.
For example, insert **Select Context** between the input and return activities.
Return its Context and keep tool calls together with their results.
Publish the workflow. Select the new revision under **Reason and act** in each layer that should use it.
Publish and activate each changed parent. You can select different managers for the two layers.
A custom transformation owns context reduction. Its output must fit the configured limits.
Orux still supplies the agent identity and enforces tool permissions. Discovery has no Shell access.

If validation rejects a disposition, **Prepare correction** creates a separate Context.
**Correct disposition** uses Custom Inference once, without tools or another management pass.

### Upgrade or roll back

These instructions apply to published workflow revisions in the current installation.
Use [fresh state](administration.md#start-with-current-development-state) for an incompatible runtime version.

1. Open **Brain**.
2. Expand **Workflow and recovery**.
3. Choose an unused workflow ID.
4. Select **Create callable brain draft**.
5. Inspect the installed dependencies and their grants.
6. Copy the local policies that you want to keep into the new draft.
7. Check and publish the draft.
8. Review and activate its exact version.

![The recovery panel can prepare a separate coordinator draft.](images/brain-adopt.png)

Use these read-only previews to compare installed definitions with supplied definitions.

```sh
python3 clients/orux.py brain/template '{"capability":"read_memory"}'
python3 clients/orux.py brain/template '{"capability":"search_memory"}'
python3 clients/orux.py brain/template '{"capability":"memory_tree"}'
python3 clients/orux.py brain/template '{"capability":"remember"}'
python3 clients/orux.py brain/template '{"capability":"task"}'
python3 clients/orux.py brain/template '{"capability":"progress"}'
python3 clients/orux.py brain/template '{"capability":"manage-context"}'
python3 clients/orux.py brain/template '{"capability":"discovery"}'
```

Merge any local edits in the designer. Publish the callable revisions before creating the new coordinator draft.
The coordinator requires the current input schemas, grants and outcomes for its dependencies.
Review and activate Discovery independently. Restore earlier published revisions to roll back.
For background-led learning, select **Automatic review** under **Discovery intake**. Resume Discovery when ready.
Custom workflows can still add `remember` to save a separate finding.
The coordinator can request progress or search tasks when it needs more information.
Keep the same database for sessions, knowledge, obligations and [spending history](weekly.md).

The management equivalent for a coordinator draft is `brain/template` with `{"install":true}`.
It publishes missing dependencies and returns the bound coordinator design.
With empty parameters it only resolves installed dependencies.
Save the design with a new ID and `dataVersion: 2` through [workflow authoring](api.md).
A restricted model alias must also permit the new ID.

Installation publishes one ordinary workflow at a time.
A failure can leave published dependencies or an unpublished draft.
Resolve any name conflict before retrying. Preserve operator edits.
A new installation rejects a conflicting published design.
Adoption checks callable input, outcomes and grants. Review the behaviour of existing compatible revisions before activation.
A changed provider grant may require manual rebinding in the designer.
Orux never copies [integration approvals](grants.md#approve-a-brain-for-beax) or [procedure grants](managed-publication.md) to another revision.
The operator can restore the previous working revision or the installed default.
Restoration preserves the approved command profile.

## Control command access

An upgrade preserves the selected environment and its pinned revision.
Brains without an environment remain on **No environment**.
The updated command client changes the runtime fingerprint.
Review the effective account, tools and directory before applying a changed profile again.
See [profile restoration](environments.md#brain-execution-profiles) before rolling back a workflow.
Approve delegated revisions separately for each newly activated brain.
The revised template enables **Brain Shell** on **Reason and act**.
You can also select that checkbox on a Custom Agent or Managed Agent in your own draft.
Review, publish and activate the revision before you [select a command profile](operations.md#set-up-the-brain).
Keep validation and correction free of commands.

![Reason and act has Brain Shell enabled in the workflow designer.](images/brain-shell.png)

An authorised operator turn can use Shell when both the workflow and the profile allow it.
Integration messages cannot use this access.
A command cannot change its own profile or approve another workflow.
[Approve delegation separately](environments.md#delegate-from-shell).

## Follow a decision

Open the execution record to inspect the inputs, tool results and settlement for an operator message.
Check the conversation ID before you interpret earlier exchanges.
The integration path restricts history to the caller and conversation.

## Change the decision policy

Edit **Prepare context** to change the instructions for each workflow.
Keep foreground duties and personality in the setup instructions.
Discovery receives the agent name and the shared rules for handling evidence.
It uses its own maintenance instructions and the `recall` and `encode` tools.
Orux uses one writer for original exchanges and Discovery summaries.
Both use the same sequence of memory IDs, such as `m12`.
The next exchange can skip a number when Discovery creates a memory.
Existing IDs remain valid. Revisions keep their original ID.
Titles can contain up to 160 characters. Descriptions can contain up to 512 characters.
Orux derives these labels from the message and reply for automatic capture.
Both paths validate the same fields and retain the complete content.
Workflow and request byte limits still apply.
Discovery receives recent exchanges in `window` and related memories in `memories`.
Each summary links to its source exchanges. Discovery can revise or merge eligible summaries.
It cannot edit or retire original exchanges. Existing redirects remain in effect.

Orux reads the default instructions and tool contracts directly from the workflow templates.
Existing installations keep their published templates until you activate new revisions.
The runtime applies role separation and resumption guidance independently of the template version.
The coordinator can request the five [memory and task tools](#continue-a-discussion) without command access.
The [published input contracts](../src/Orux.Hosting/Cognition) describe their arguments.
Custom workflows can bind additional capabilities.

### Validate the final decision

The callable coordinator accepts ordinary text or a disposition.
A handled disposition requires a reply and can include [obligations](commitments.md).
Use managed calls to save discoveries, change knowledge or request authorised work.
The callable settlement contract rejects inline learning and procedure changes.

**Validate settlement** checks the answer against the authenticated stimulus.
Invalid answers take one **Correct disposition** inference without tools.
The correction receives the validation reason and a bounded excerpt of the proposal.
For operator requests, it also receives the original message.
The correction should preserve the intended decision, including deferrals, or report failure.
For a prediction it also receives the original prediction and available observation.
The workflow never repeats the action to correct the answer.
Inspect the validation output in execution details to diagnose a rejection.
A second invalid answer fails the decision.

Once the activation spends its tool allowance, the next model request omits tools.
It can finish with an answer if inference capacity remains.
Orux still checks the allowance at admission.

Discovery validates experiment judgements independently of ordinary replies.
It rejects malformed judgements with `invalid_prediction_output`.
A deadline alone permits only `unknown`.

## Compose a different workflow

The coordinator accepts one string and returns one string.
The input contains a JSON stimulus. The result can be a plain reply or a disposition.
A workflow can return `{"disposition":"failed","reason":"invalid_prediction_output"}` after exhausting its correction budget.
Orux records the failure without retrying the review.
Custom workflows can keep their existing reply contracts or use either validator independently.
A stateless workflow can answer directly without selecting a context or writing working history.

**Agent records** takes a string and returns a string.
Set **method** in the activity configuration. Bind the request to a literal or an upstream result.
JSON requests and results use text encoding.
The runtime derives the current event and authority from the execution.
An ordinary submission cannot obtain access by copying a stimulus or session ID.
A synchronous callable can use the same facilities within the activation.
A delegated workflow has an independent lifetime and does not inherit this access.

| Method | Request and result |
| --- | --- |
| `orient`, `settle` | Assemble an authenticated view and validate a final reply respectively. |
| `attend`, `retrieveGraph` | Select a subject or search evidence independently. |
| `forecast`, `compare` | Read the current review or compare topic evidence for inference. |
| `investigate`, `predict`, `remember`, `define`, `encode`, `compact`, `retire` | Implement the corresponding callable contracts above. |
| `contexts` | Lists active objectives, cues, revisions, recent accesses, sizes and outstanding responsibilities. |
| `catalogue` | Supplies a short comparison prompt or empty text when the default workflow can skip comparison. |
| `context-history` | Reads original turns by `contextId`. Use `after` for pagination and `archive` for retired generations. |
| `candidates` | Searches for ranked notes, documents and approved beliefs without selecting a context. |
| `recall` | Accepts a selection object. Returns the stimulus with selected evidence and history. |
| `search` | Searches personal documents by `query`. Optional fields are `name`, `semantic` and `follow`. |
| `obligations` | Records an array of [intentions and expectations](commitments.md) before an action. |
| `history` | Reads `reflect` from a decision. Returns the original pending turns, summary, memories and obligations, or empty text. |
| `replace` | Commits a summary, reflection checkpoint and optional discoveries together. |
| `save` | Stores an array of discoveries. Returns the saved documents. |
| `checkpoint` | Tests proposed procedures and saves a handled decision before optional learning. It returns the decision for settlement. |
| `learn` | Applies discoveries or an authorised [procedure revision](managed-publication.md) from a handled disposition. Returns the disposition for settlement. |

For deterministic selection, replace the attention model with a literal selection or a callable that produces one.

```json
{"contextId":"release","objective":"Verify the release","query":"compiler","turns":3,"consult":"build"}
```

Omit `consult` when the other context does not exist.
Consultation leaves the two histories separate.
Set `retain` to false to omit the current turn from working memory.
The inbox still records the outcome.
The default attention workflow accepts up to six turns.
The selection can also specify a document type in `name` or disable `semantic` or `follow`.
The default search uses exact references, full text, related documents and available [embeddings](documents.md).
The result reports incomplete semantic coverage through `semanticComplete`.
The default coordinator does not automatically insert personal documents into user messages.
A custom coordinator can request personal documents through `recall` or `search`.

## Learn from experience

The agent can save [procedural memories and reminders](learning.md#procedural-memory-and-associative-recall).
These short cues can influence the first action without loading the full document.
Executable procedures still require their usual grants and trials.

The following handled disposition creates a personal document type and its first record.

```json
{
  "disposition": "handled",
  "reply": "The import passed without the old library.",
  "learning": [{
    "name": "compatibility",
    "version": 1,
    "definition": {
      "name": "compatibility",
      "version": 1,
      "schema": {
        "type": "object",
        "properties": {"finding": {"type": "string"}},
        "required": ["finding"]
      },
      "index": {"exact": [], "semantic": ["finding"]}
    },
    "payload": {"finding": "The import passed without the old library."}
  }]
}
```

Omit the definition when adding more records of the same type.
Use `id` and `expectedRevision` to revise an agent-authored record.
Include the next definition version and a conforming payload to migrate it.
Use [document links](documents.md) to preserve supporting or contrary evidence.
A batch accepts up to eight discoveries within 16,384 characters.
Orux records the receipt and all changes in one transaction.
A retry of the same event returns the original surviving revisions.
Forgetting a document removes its payload from replay results and preserves the receipt.
A retry cannot restore forgotten content.
An upgrade preserves receipts for earlier batches with surviving learned revisions.
Orux cannot reconstruct receipts for earlier empty batches or previously forgotten batches.

Use `{"operationId":"trial-1","learning":[]}` for a named `save` operation.
A replacement or handled decision can also include `operationId`.
Use a different name for each independent operation within an event.
Orux rejects changed learning or replacement data under the same name.
The original array form of `save` identifies the operation by its contents.
An unnamed replacement uses the context and expected revision.
An unnamed handled decision has one learning operation per event.
Each learned revision exposes up to 64 distinct source identifiers in `evidenceEvents`.
Earlier revisions preserve their own evidence.
The agent can keep guidance, skills or proposed brain revisions in these documents.
Saving guidance cannot grant permissions or activate a brain revision.

The operator retains control of operator notes and [approved beliefs](learning.md).
The agent can learn ordinary personal documents without operator review.
An integration can only recall handled turns from its own granted conversation.

### Recover a decision

A failed callable can return a diagnostic to the decision loop.
A discovery already saved survives a later failure.
The following recovery rules apply to graphs that checkpoint a decision before optional learning.
An invalid summary or a concurrent edit can fail the reflection run.
The inbox can still show a handled message and a valid reply.
The saved decision preserves obligations. The failed replacement leaves the original observations pending.
The next relevant activation can request another bounded page. Idle time causes no retry.
A workflow can use `learn` and `replace` without a checkpoint when it requires both steps to succeed.

Orux can recover a saved decision after interruption of an isolated inference request.
The usage reservation and uncertain execution remain visible.
Uncertain external actions still require [operator recovery](operations.md#change-or-recover-the-brain).

If settlement needs more space after failed reflection, the inbox shows `deferred` with reason `attention_capacity`.
Reduce retained detail or adjust the limits under **Working contexts**.
Orux retries settlement when capacity changes. It reuses the decision without repeating actions.
A conflicting obligation fails that decision and leaves unrelated messages available.

Manual reduction and emergency reduction only change retained detail.
Neither operation advances the reflection checkpoint.
If the workflow leaves insufficient space, Orux reduces the oldest eligible context first.
An emergency retirement can leave unevaluated evidence in the archive.
Use `context-history` with `archive` for deliberate investigation.
The runtime enforces maximum storage, request budgets and execution permissions across strategies.
Shared coordination excludes interactive waits and inherited session history.
Only authorised operator turns can use [Brain Shell](#control-command-access).
Use authorised delegation for independent work.


### Yield an investigation

With an operating allowance, an operator task can return a deferred disposition with a future UTC wake.
Use a brief progress note as the reason. The next activation receives this note and bounded prior execution evidence.
Review receipts before continuing. A deferral keeps the original objective and gives the worker time for other stimuli.
Use **Progress** to compare current usage with `progress.cumulative` across activations of this event or Discovery item.
The totals include model requests, reported tokens, unsettled requests, shell commands and nonzero exits.
Check `pressure.waitingOperators` before deciding whether to yield.
At the end of the cumulative execution lease, Orux saves the deferral and checks the operating allowance again before resuming.
Waiting between activations does not consume execution time.
A yield occurs at a workflow boundary. An urgent message cannot safely interrupt an arbitrary command in progress.
Operator cancellation remains available.

[Staged compaction](#set-a-preferred-input-size) keeps the current input, system messages and newest live tool batch together.
An oversized batch can still prevent inference.
Use `read_memory` to recover earlier recorded results.

### Compare effort with progress

The supplied coordinator can use **Progress**. It reports work, command receipts, commitments and runtime load.
The operator can set weekly admission limits independently. The supplied workflows receive no automatic weekly balance warning.
A low balance does not shorten associative reminders. Explicit operator instructions and recovery evidence still apply.

During tool use, Discovery receives updated request counts and reported input and output tokens for this activation.
The foreground can request these figures through Progress. Historical reminders do not include live spending updates.
Counts include child calls. Unsettled usage can change. Use Progress to inspect prior activations and command results.
Compare new evidence, verification and outcomes with the effort spent. Harder work can justify more effort.

### Estimate and track an objective

Orux meters ordinary requests automatically. Use **Task** when an outcome warrants independent tracking across requests.
Describe the responsibility and acceptance conditions in the objective. Leave implementation planning to the agent doing the work.
A task record grants no authority and schedules no work.

Search by part of an objective before estimating. The tool returns up to four recently updated tracked tasks.
A text search can also return a separate `comparableEffort` summary. It does not create or link a task.
Discovery receives this summary automatically when a retained message, relevant history and space are available.
The foreground can request the full comparison through Task. Orient can supply a compact summary automatically.
Use estimates before choosing between alternatives, committing work, delegating or deciding how much to investigate.

Orux compares words in recent handled operator requests from the same execution profile.
It scans up to 256 requests and samples up to 24 matches. It excludes the originating request, later arrivals and unsettled work usage.
The summary includes implicit work even when the agent did not create a task. It contains no earlier messages.
Disable recall to omit these comparisons. A match does not prove the workloads are equivalent.
Medians cover foreground work and descendants. Compare input, output, requests, commands and elapsed time separately.
The median total can differ from the sum of the input and output medians. A nonzero exit can be an informative probe.
A handled request does not guarantee delivery. Compare costs with actual outcomes before changing a procedure.
Use an ID alone to read one task. Reads do not charge the current request to that task.

```json
{"search":"webhook"}
```

Create a task with a stable ID. Estimate total work tokens and elapsed minutes when useful.
Record uncertainty and assumptions in the optional basis.

```json
{"id":"beax-hooks","objective":"Deliver verified GitHub webhooks in Beax","state":"open","tokens":200000,"elapsedMinutes":90,"basis":"Assumes the existing event adapter supports verification."}
```

On each later request that contributes work, supply the same ID and state.
The state can be `open`, `completed` or `abandoned`. The original objective stays fixed.
An update can revise the total estimate. Orux retains all estimates and shows the first and three latest estimates.
An identical update within a run is idempotent. Updates persist immediately as agent assessments.
Read the task after settlement to check the final usage.

```json
{"id":"beax-hooks","state":"completed"}
```

Each operator request can belong to one task. Membership includes earlier actions in that request and its continuations.
Orux counts each linked execution once per layer, including delegated descendants.
The work total excludes review and Discovery tokens. Shared investigations can appear under more than one objective.
Use the weekly ledger for billing. The post-failure count includes productive work after the first nonzero exit.

`elapsedSeconds` spans the first work run through the last recorded update, including gaps between requests.
`executionSpanSeconds` combines overlapping work intervals and excludes gaps. It includes waits within a run.
Neither figure measures CPU time. Unsettled usage and running intervals can change.
Compare estimates with similar successful and unsuccessful tasks before deciding whether a discrepancy warrants investigation.

### Compare the cost of experience

Discovery receives `originEffort` for eligible experiences. The figures come from the execution ledger.
A nonzero exit can reveal information or test an assumption. Consider what another attempt could teach before avoiding it.

| Field | Meaning |
|---|---|
| `commands`, `nonzeroExits` | Shell admissions and observed nonzero exits in the work tree. |
| `inputTokens`, `outputTokens` | Reported usage for the originating task, including continuations and descendants. |
| `afterFirstFailureTokens` | Work tokens for requests that started after the first settled nonzero exit. |
| `reviewTokens` | Tokens for linked forecast reviews and reconsiderations. |
| `discoveryTokens` | Tokens for linked Discovery work so far. A batch can serve several experiences. |
| `unsettled` | Requests whose usage remains provisional across these layers. |

The post-failure figure includes subsequent productive work. It measures timing and cannot establish avoidable cost.
Do not add it to the work total. Do not sum shared investigations across episodes.
Use the installation ledger for actual budget decisions.

Discovery can receive `procedureEffort` with reminders when space permits.
Progress exposes the same comparison under `progress.procedureEffort` after presentation or recall.
Each sample describes a retained experience cited by a visible procedure in the same execution profile.
The comparison includes up to three recent samples. A citation does not prove that the procedure ran.
Consider likely recurrence, uncertainty, effort and risk before changing a procedure or investigating further.
Review the coordinator, Progress and Discovery templates before adopting the new instructions.
