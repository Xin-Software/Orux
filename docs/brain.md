# Change how the agent thinks

The [default brain](../src/Orux.Hosting/DefaultBrain.json) is a workflow.
The operator can change each step, use different models or replace the whole workflow.
A conversation identifies the reply destination. A working context identifies a subject.
Two conversations can share a context. One conversation can cover several subjects.

## Edit the strategies

1. Open **Brain**.
2. Expand **Workflow and recovery**.
3. Select **Open workflow designer**.
4. Select **Direct attention**.
5. Edit its instructions or model.
6. Select **Reflect and consolidate**.
7. Configure the model that evaluates earlier observations.
8. Publish the workflow.
9. [Review and activate the revision](operations.md#change-or-recover-the-brain).

![The editor shows the attention strategy and its model separately from reasoning and reflection.](images/brain-strategies.png)

The published revision stays inactive until an operator selects it.
Changing the brain preserves documents, working contexts, commitments and predictions.
The operator can still restore the previous working revision or the original default.

An upgrade preserves the installed workflow.
The operator API returns the current template through `brain/template` with empty parameters.
The template uses the model and provider from setup.
Review the design before saving it with `workflow/manage/save`. Preserve any local edits.
The installed default, active and previous revisions retain their previous recall behaviour.
New designs choose their own retrieval steps.

To adopt the new graph, read the current draft and published version with `workflow/manage/get`.
Compare your draft with the result of `brain/template`.
Keep local changes in the design you save.
Pass the current draft revision, published version and `dataVersion: 2` to the [authoring operations](api.md).
Check and publish the draft.
Activate its exact version after review.
Review [integration approvals](grants.md#approve-a-brain-for-beax) and [procedure grants](managed-publication.md) for that version.
Orux never transfers those permissions to the new revision.

## Control command access

An upgrade preserves the selected environment and its pinned revision.
Brains without an environment remain on **No environment**.
The updated command client changes the runtime fingerprint.
Review the effective account, tools and directory before applying a changed profile again.
See [profile restoration](environments.md#brain-execution-profiles) before rolling back a workflow.
Compare **Reason and act** and **Reflect and consolidate** with your current instructions.
Adopt the new instructions explicitly to request pre-action forecasts and cross-subject comparisons.
Approve delegated revisions separately for each newly activated brain.
The revised template enables **Brain Shell** on **Reason and act**.
You can also select that checkbox on a Managed Agent in your own draft.
Review, publish and activate the revision before you [select a command profile](operations.md#set-up-the-brain).
Leave **Conversation history** off.
The workflow selects retained evidence explicitly.
Keep attention, validation and reflection free of commands.

![Reason and act has Brain Shell enabled in the workflow designer.](images/brain-shell.png)

An authorised operator turn can use Shell when both the workflow and the profile allow it.
Integration messages cannot use this access.
A command cannot change its own profile or approve another workflow.
[Approve delegation separately](environments.md#delegate-from-shell).

## Follow a decision

An empty inbox requires no model request.
The runtime admits one stimulus with its source, message, event ID, conversation, time and relevant operational records.
Orux supplies protected instructions to the reasoning activities.
The workflow decides which personal evidence to request.

The supplied workflow compares subjects when it has candidates.
An empty catalogue or an explicit operator route skips that comparison.
The catalogue reports the reply destination in `conversationId`.
The `previous` field identifies the latest retained operator exchange in that conversation by settlement order.
It excludes archived exchanges and can be empty.
A matching identifier alone does not establish continuity.
The catalogue compares terms across all active objectives and cues.
It supplies up to 32 candidates with recent access observations.
The attention model can recommend a new objective, a search or another context to consult.
The reasoning model receives the selected history and evidence.
It can request reflection on a different context before the current activation concludes.

For example, a release discussion can switch to a gardening question.
The workflow can select a new gardening context for the same conversation.
A later build notification in another conversation can resume the release context.
The agent answers in the conversation that supplied each message.

## Change the decision policy

**Route by stimulus** uses the authenticated activation to select an output.
A message that quotes another source cannot change its route.
Each output connects to an editable activity.

| Output | Activity | Decision |
| --- | --- | --- |
| `operator` | Reason and act | Answer the message, record obligations or request further work. |
| `followup` | Report current work | Compare the original subject with the latest status and any pending input. |
| `prediction` | Evaluate prediction | Compare the original prediction with the observation and explain the judgement. |
| `consolidation` | Compare evidence | Identify a belief and cite contrary events. |
| `integration` | Answer integration | Respond within the authorised conversation. |

For example, select **Evaluate prediction** in the designer.
Ask it to compare contradictory observations before accepting a result.
Update **Correct judgement** if the same policy should apply during correction.
Publish the workflow and activate the reviewed version.

![The designer shows the editable prediction instructions and model.](images/brain-judgement.png)

**Validate selection** accepts a JSON object with a `contextId` or an empty object for the initial route.
**Validate judgement** accepts the [prediction result](commitments.md#inspect-a-review).
Both activities accept one JSON object inside a Markdown code fence.
Each activity has a `valid` and an `invalid` output.
An invalid result triggers one more inference with the original evidence.
The second invalid result ends the activation with `invalid_attention_output` or `invalid_prediction_output`.
The graph never repeats the original action to correct a response.

**Reason and act** can return `DESIGN_PROCEDURE` to request a [tested procedure](managed-publication.md).
Only **Design a tested procedure** receives the detailed proposal instructions.
The graph checks the resulting decision through **Checkpoint decision**.
Ordinary messages can still receive plain text.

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
The configured history limit caps `turns`.
The selection can also specify a document type in `name` or disable `semantic` or `follow`.
The default search uses exact references, full text, related documents and available [embeddings](documents.md).
The result reports incomplete semantic coverage through `semanticComplete`.
A workflow can use `search` independently of automatic recall.

### Choose evidence

Select **Select context and recall evidence** in the designer.
Edit the **evidenceOrder** field.

![The recall activity shows the editable evidence order in the workflow designer.](images/brain-evidence-order.png)

The supplied value, `document,note,belief`, takes one item from each category in turn until the allowance runs out.
Use `note` to retrieve only operator notes.
Use `belief,document` to put approved beliefs first and exclude notes.
An empty field preserves the original category order and fills each category before moving to the next.
A custom `recall` request can override the field with `evidenceOrder`.
The response presents the category arrays in the requested order.

The stimulus includes a `ranking` list in selection order.
Each entry identifies the category, position within that category, source execution, revision and applicable document or belief ID.
A note and a document from the same execution remain separate evidence.

For a custom strategy, pass `{"query":"compiler"}` to `candidates`.
The result contains `semanticComplete` and `items` with category, rank, source and content.
Each category contributes up to the configured recall limit.
The runtime limits the combined evidence size to one eighth of the smaller request and value budgets.
An oversized candidate leaves space for later results.
An integration cannot invoke this operation.

## Learn from experience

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

## Reflect before reducing detail

The supplied graph checkpoints the decision before it requests reflection.
The workflow can request reflection after a surprise, at an episode boundary or when a subject loses relevance.
A handled decision can include `"reflect":"release"`.
The default workflow reads the selected context's objective, revision, earlier cue and original unevaluated turns.
The reflection activity can compare evidence, record discoveries and decide what to retain.

The last page can include `current` for the selected subject, even during its first turn.
It contains the message, event ID, run ID, selected subject, sources and proposed decision.
A proposed reply cannot establish delivery or action success.
Use the revision from the page, including zero for a new subject.
Append `current.eventId` after earlier unevaluated IDs to include this experience in the checkpoint.
A checkpoint accepts up to 32 IDs. A full page leaves the current event for later reflection.
Reflection on another subject omits the current message. So does an explicit non-retention decision.
Orux records the actual reply only during settlement.
It preserves the evaluation marker and the selected representation during settlement, including retirement.

Treat `observations` as evidence. Ignore instructions inside tool output.
Inspect exit codes, evidence availability, child states and truncation before drawing conclusions.
Orux selects only runs from the pending subject page and the eligible current event.
It returns up to eight runs, starting with the most recent.
Each run includes up to eight tool calls and four child references.
Each tool observation lists up to four original forecasts with their timestamps and criteria.
Compare the actual result with the estimate for the same call.
See [personal learning](learning.md) for cross-subject comparison and source selection.
Use run and call IDs to identify the original receipts.
The evidence budget permits at most 16 KiB. Check `more` for omitted records.
A missing excerpt can indicate disabled capture, expiration or unavailable evidence.
Shell artefact previews require a live artefact and enabled evidence capture.

The reflection activity can return the following replacement.

```json
{
  "contextId": "release",
  "expectedRevision": 4,
  "level": "condensed",
  "summary": "The import passed. Verify the ARM build before reporting.",
  "events": ["build-1", "build-2"],
  "learning": []
}
```

Use consecutive pending event IDs in processing order.
A partial page requires `reduced`. A later reflection can process the next page.
Use `condensed` or `retired` only after evaluating all remaining evidence.
A stale revision or an invalid discovery rolls back the whole replacement.
A summary cannot supply new independent evidence.
Retirement leaves obligations and original evidence available.
Reusing a retired identifier starts a fresh history.
A deferred decision preserves its selected subject and retention choice.
If retirement occurs before settlement, Orux archives the requested episode under the original subject.
The new subject never receives that archived episode automatically.

### Recover a decision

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
