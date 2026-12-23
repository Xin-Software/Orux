# Change how the agent thinks

The [default brain](../src/Orux.Hosting/DefaultBrain.json) is a workflow.
The operator can change each step, use different models or replace the whole workflow.
A conversation identifies the reply destination. A working context identifies a subject.
Two conversations can share a context. One conversation can cover several subjects.

## Continue a discussion

Open **Brain** to return to the operator conversation. You can change subject without selecting a context.
Use **New conversation** for a separate thread. Existing conversation links still work.
The default thread ID is `operator`. It belongs to the installation, so operators with shared access see the same discussion.
A separate thread isolates immediate dialogue. Authorised knowledge and subject recall can still span threads.

The supplied coordinator uses `orientSubject`. It includes recent operator exchanges in `recent`, oldest first.
Each entry has `eventId`, `message` and `reply`. The model can reply without calling Attend.
An explicit route limits this history to that route. Background notifications and integration messages do not enter it.
Recent turns preserve conversation independently of subject selection or retirement.

**Recent turns per conversation** defaults to six. Zero disables automatic dialogue and historical dialogue search.
Only complete exchanges that fit the orientation allowance appear. An oversized exchange stops the search.
Attend with `retain:false` excludes the exchange from subsequent dialogue. The inbox keeps its receipt.

[Adopt the revised template](#upgrade-or-roll-back) to enable this behaviour on an existing installation.
Older pins keep their existing orientation. Orux starts collecting dialogue with the new revision.
It does not infer retention consent from earlier inbox records.

### Identify the current subject

With prior dialogue, **Identify subject** makes one additional model request before **Reason and act**.
It sees the current operator message and recent message and reply text for the same conversation and route.
It receives no event identifiers, tools, recalled memories or Discovery links.
It skips first messages, disabled history, empty eligible history, background notifications and integration messages.

The model can name multiple subjects or indicate ambiguity. The instructions ask it to omit answers and candidate values.
This instruction cannot guarantee that the hint excludes every answer.
The coordinator passes a nonblank label of up to 256 characters as `subjectHint` for this run.
The hint cannot select a persistent context, change a route or create a relationship.
The extra request consumes time and model allowance. Edit **Prepare conversation** to change the subject instructions.

### Resume work after conversation compaction

Orux numbers retained exchanges separately for each conversation and explicit route.
After four exchanges leave the recent window, Orux can supply their excerpts in `conversationBlocks`.
Each excerpt includes an event ID, up to 96 characters from the operator and 64 from the reply.
The newest complete block keeps all four sources. Older blocks combine in aligned pairs.
Each combined block keeps the first and last source from each half. Orux supplies up to six blocks.

These are excerpts. A correction or qualification can fall outside an excerpt.
The conversation can also contain up to three older exchanges waiting for a complete block.
Use Recall to check original evidence. Compaction never rewrites the inbox or the search index.
Orux can omit blocks under pressure before it removes recent exchanges.

The supplied Attend workflow accepts a separate `checkpoint` request for unfinished work.
Copy the current `workingState.revision` into `expectedRevision`. Use zero for the first note.

```json
{"expectedRevision":7,"checkpoint":"Keep the public API unchanged. The parser tests passed. Next check the import path."}
```

Attend checks the revision before staging a draft. A mismatch returns `{"staged":false,"conflict":true}`.
Do not retry a stale note without reading the latest working state.
Orux checks again when it settles the retained exchange. A conflict discards only the draft.
A successful update replaces the previous note.
Orux supplies it as `workingState` in the same conversation and route, independently of the recent window.
The note can use up to 2,048 UTF-16 code units. Send an empty checkpoint to clear it.
After a clear, `workingState` contains only the new revision. Use that revision for the next write.
A checkpoint is a working note. Check any claimed outcome against the underlying evidence.
It can drop out of a request under pressure without changing the saved note.
Zero history disables these features. Older Attend contracts without `expectedRevision` can only create the first note.
Update Attend to replace or clear notes. Upgrades preserve settled notes and ignore drafts without a verified revision.

### Search older exchanges

[Recall](../src/Orux.Hosting/Cognition/recall.json) can search earlier operator messages and replies without prior Attend or Remember calls.
Only a foreground operator request can retrieve dialogue from its own conversation and route.
An unrouted request sees only unrouted exchanges. Integration and Discovery requests cannot search dialogue through Recall.
[Discovery](discovery.md#review-memory-relationships) can receive a scoped set of excerpts for an eligible opportunity.
The usual permissions for notes, documents, beliefs and subject history still apply.

For example, the agent can request `{"query":"Orux memory second option","evidenceOrder":"dialogue"}`.
The tool returns selected exchanges in settlement order. Each contains the original message, reply, event ID, run ID and sequence.
Recall follows links in both directions. It gives priority to corrections when the results compete for space.
A single match can also bring in the next eligible exchange. The field `matched: false` identifies additional context.
Use `{"query":"event:release-12","follow":false,"evidenceOrder":"dialogue"}` to inspect one exchange without expansion.
Check the sequence and the source of each assertion before relying on an earlier reply.

SQLite indexes retained dialogue on upgrade. The index uses the existing records as its source.
It searches keywords in both roles and gives operator text more weight. It does not require embeddings.
A document name filter disables dialogue search. A zero recall limit also disables it.
The search skips excluded exchanges and sources whose operator note was revised or forgotten.
Searching leaves the recent window, subject selection and personal knowledge unchanged.

For an existing installation, review [the supplied Recall revision](#upgrade-or-roll-back).
Set the **Agent records** method to `retrieveGraph`. Include `dialogue` in **evidenceOrder**.
Review the description and input schema, including the optional boolean `follow`. Existing pins keep the previous behaviour.
Publish Recall, rebind the coordinator and activate the reviewed version.

### How earlier exchanges attract attention

The supplied coordinator can include a single `memoryLink` in an operator request.
The cue names both events, the relationship, its origin and a short excerpt from the newer operator message.
It belongs to the memory section. The context manager can remove it under pressure.
Zero history or zero Recall disables this automatic cue.

Orux compares the current message with up to 64 eligible exchanges in the same conversation and route.
It skips the recent window and requires a linked exchange with at least two shared terms.
The score adds 16 points per distinct shared term, up to six terms.
Each newer eligible exchange subtracts one point. Scores of 16 or less do not qualify.
The newest match wins a tie. Reading a cue does not refresh it.

Orux follows up to three further corrections. A longer chain can suppress the cue.
Treat the excerpt as evidence. Check the full source with Recall before relying on a partial correction.
The score measures relevance to this request. It does not measure the accuracy of a relationship.

### Interpret and correct memory links

Read `relationships` from `from` to `to`. For example, `event:b supersedes event:a` means that b revises a.
Both exchanges remain available. Check the messages to see which part changed.
A link describes evidence. It cannot grant permission or change protected knowledge.

Orux looks for English messages that start with “Correction”, “Replace” or “Supersedes”.
It compares up to 32 earlier eligible operator messages and requires at least two shared terms after filtering.
The strongest match wins. The most recent wins a tie.
These links have `origin: inferred`. They can miss paraphrases or connect unrelated requests.

An operator can confirm a link with this RPC call.

```json
{"method":"brain/associate","params":{"newer":"b","older":"a","kind":"supersedes","active":true}}
```

Use event IDs in settlement order within the same conversation and route.
Other kinds are `supports`, `contradicts` and `related`.
Set `active` to false to withdraw that link. Rebuilding the index preserves withdrawals.
Discovery can revise inferred links. Its changes have `origin: discovery`.
An operator action protects that pair against further Discovery edits, including after withdrawal.
Operator links have `origin: operator`. Source records use `record` and document links use `link`.

Operators can inspect [Discovery reviews](discovery.md#review-memory-relationships) without changing the link.

```sh
python3 clients/orux.py brain/relationship-history '{"newer":"b","older":"a"}'
```

The result contains up to 16 reviews, newest first. Pass the lowest returned revision as `before` for the next page.
The query omits unavailable pairs and hides assessment details when a citation becomes unavailable.
This history covers Discovery changes to exchange links. Operator overrides and heuristic suggestions remain separate.

Recall also follows links between current personal documents, including procedures.
Changing either revision invalidates the old connection. Save a new link after reviewing the change.
A document name filter or `follow: false` disables graph expansion.
The agent chooses when to search. The graph adds no standing transcript to the prompt.

## Edit the strategies

[Brain setup](operations.md#set-up-the-brain) supplies one editable brain.
Setup publishes the coordinator and its [library](../src/Orux.Hosting/Cognition).
Open **Workflow and recovery** and select **Open workflow designer** to customise the coordinator.
Use a model that supports function calls.
Allow the workflow IDs that use each model alias. Older coordinators can still require `evaluate`.
Each inference workflow receives the configured provider grant and any required model alias grant.

![The setup form shows the background learning option and execution profile.](images/brain-setup.png)

**Orient** reads trusted records. **Reason and act** can request tools repeatedly or reply immediately.
**Settle** checks the response. The inbox commits the result to the original conversation.
Changing the execution profile leaves these steps intact.
To retain or resume a subject, supply `contextId` to **Attend** unless an explicit route selects the subject.
Use `consult` to inspect another subject without retaining the current turn there.

![The designer shows the coordinator with its callable workflows.](images/brain-callable.png)

### Manage inference context

Both the coordinator and Discovery use **Custom Agent** for **Reason and act**.
**Prepare context** builds the reasoning input. Edit that activity to change the initial instructions or input.
The agent appends its responses and tool results to this Context.
The **Context management workflow** receives it before the first model request and again after each tool batch.
Its output replaces the working Context. There is no second conversation history.
This affects the current activation only. **Attend**, **Compact** and **Retire** still manage persistent subjects.

Both layers pin a revision of [Manage context](../src/Orux.Hosting/Cognition/manage-context.json).
The supplied workflow returns its input unchanged. Orux handles this direct connection inline.
It adds no model request, child execution or tool charge.
Under capacity pressure, Orux can omit older complete exchanges from the request or checkpoint.
A single oversized exchange can still exceed capacity.

### Set a preferred input size

On **Reason and act**, expand **Input sections**. Enable section preferences for the supplied manager.
Set a token count or a whole percentage of the model window. Leave both blank to inherit the model setting.
Publish and activate the parent workflow. Discovery can use a different preference.

For a model default, add this property to the model profile in `ORUX_MODEL_PROFILES`.

```json
{
  "Sections": {
    "preferredPercent": 25,
    "shares": { "conversation": 20, "memory": 15, "work": 20, "execution": 45 }
  }
}
```

Use `preferredTokens` instead for an absolute preference. A percentage requires a known window.
Without a size setting, Orux tries 25% on windows of at least one million tokens.
Smaller or unknown windows use only applicable hard limits by default.
A workflow can override size and shares independently. Shares must total 100.
A supplied shares object uses the example defaults for omitted entries.

New templates set `contextWorkflow.sections` to `{}` to inherit preferences.
Older assignments without that property keep their previous behaviour.
Changing a model profile changes its revision. Review affected workflow pins before adoption.

Orux deducts fixed instructions and tools before applying the shares. Sections can borrow unused space.
A healthy request retains the original messages. Under pressure, Orux first considers sections above their share.
It can release whole older dialogue pairs, optional cues and complete tool batches.
Memory-only batches contain Recall, Investigate or Explore calls. Mixed batches stay together under execution.
Orux preserves the newest dialogue pair at the preferred size. A hard limit can remove that pair.
The current request and latest tool batch can exceed the preference.
Orux rejects input that still exceeds a hard limit after reduction and output reservation.
Selection leaves stored dialogue unchanged. Use [Recall](#search-older-exchanges) for older turns.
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

Existing installations keep their published revisions. Review the [upgrade instructions](#upgrade-or-roll-back)
before adopting the new coordinator and Discovery.

### Replace reflection

1. Open **Workflows**.
2. Open `reflect`.
3. Select its **Reflect** inference activity.
4. Edit its instructions, model or output limit.
5. Check the callable grants if you change providers or model aliases.
6. Publish the workflow.
7. Open the active brain in the designer.
8. Select **Reason and act**.
9. Under **Tools and callable revisions**, replace only the old `workflow:reflect@` binding.
10. Publish the coordinator.
11. [Review and activate the revision](operations.md#change-or-recover-the-brain).

![Reflection has its own model and instructions.](images/brain-callable-reflect.png)

Publishing a child leaves existing callers on their pinned version.
The new coordinator can keep the same instructions and every other binding.
A synchronous call shares the activation's authority and execution limits.
An independent comparison needs [a separate authorised workflow](learning.md) and a bounded evidence snapshot.
The child cannot access personal records through its parent's activation.

### Upgrade or roll back

An upgrade preserves the installed coordinator, drafts, sessions, documents, obligations and grants.
New installations use the supplied coordinator. An upgrade keeps the active workflow until you replace it.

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
python3 clients/orux.py brain/template '{"capability":"attend"}'
python3 clients/orux.py brain/template '{"capability":"recall"}'
python3 clients/orux.py brain/template '{"capability":"task"}'
python3 clients/orux.py brain/template '{"capability":"interest"}'
python3 clients/orux.py brain/template '{"capability":"predict"}'
python3 clients/orux.py brain/template '{"capability":"budget"}'
python3 clients/orux.py brain/template '{"capability":"manage-context"}'
python3 clients/orux.py brain/template '{"capability":"discovery"}'
```

Merge any local edits in the designer. Publish the callable revisions before creating the new coordinator draft.
Existing pins keep their original contracts. Older Attend pins lack search. Older Interest pins lack priority and opportunity.
Older Predict pins may omit procedure citations, intention text or command comparison. Review Predict before rebinding the coordinator.
Review and activate Discovery independently. Restore earlier published revisions to roll back.
For background-led learning, select **Automatic review** under **Discovery intake**. Resume Discovery when ready.
Without Discovery, the foreground can still call learning tools. Orux does not schedule retrospective learning on installation.
The runtime sends live effort updates to Discovery only. Orient can supply compact [historical expectations](learning.md#historical-expectations). Custom foreground workflows can call Progress or search Task.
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
Compare **Reason and act** and the **Reflect** workflow with your current instructions.
Adopt the new instructions explicitly to request pre-action forecasts and cross-subject comparisons.
Approve delegated revisions separately for each newly activated brain.
The revised template enables **Brain Shell** on **Reason and act**.
You can also select that checkbox on a Custom Agent or Managed Agent in your own draft.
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

Use [Discovery controls](discovery-ui.md) to review background work and manage approved sources.

An empty foreground inbox requires no foreground model request.
The runtime admits one stimulus with its source, message, event ID, conversation, time and relevant operational records.
Orux supplies protected instructions to the reasoning activities.
The workflow decides which personal evidence to request.

Orientation includes the original destination, stage, explicit route, previous retained subject and recent context cues when available.
It shows up to twelve subjects and four pending discoveries.
Use Attend with `{"search":"Flare"}` to find older subjects by identifier, objective or summary.
An empty search lists subjects. Increase `offset` by twelve while `more` is true.
Search does not select a subject. Use `consult` with `after` to page through earlier evidence.
Only a selection changes the working subject.

New installations limit active detail by bytes alone. Existing installations keep their previous context count.
Set **Maximum contexts** to zero to remove the count limit.
The recent turn setting controls automatic loading. It does not delete retained turns.
Orux loads complete recent exchanges within one third of the smaller request and value byte limits.
The model context window still applies.
The foreground handles the immediate request. Relevant reminders and subject cues are evidence for its judgement.
Forecasts, estimates, memory writes and explicit investigations remain optional tools.
With [automatic Discovery](discovery.md#automatic-intake), the foreground can leave routine learning to the background workflow.
A forecast can record the desired outcome separately from the expected outcome.
Discovery weighs recurring difficulties against the likely benefit, effort and risk of changing the approach.
An opportunity does not require an extra model call on every turn or a fixed reward score.
### Deliberate experiments

Routine work uses [historical expectations](learning.md#historical-expectations). It requires no forecast.
Use **Predict** when a specific hypothesis is worth testing. Its receipt supplies the prediction before the action.
The operator prompt can include a `predictions` array. Each entry contains an ID and the original `forecast`.
Orux prioritises exact event matches, including across conversations. It also considers the selected subject
or an unassigned prediction in the same unassigned conversation. It supplies up to eight entries as space permits.
The agent can change course. A forecast provides evidence and grants no authority.

Adopt the [Discovery](discovery.md) revision with **Route experiment** first. Resume it after review.
Then activate the coordinator with `orientSubject`, `orientDialogue` or `orientExperiment`. These methods select background evaluation for new expectations.
The originating coordinator revision determines how Orux routes a later review. Existing pins retain their behaviour.

Review the Predict contract, coordinator and Discovery instructions together before adopting these changes.
Existing pins remain valid.

A due review includes the original forecast and any recorded observation.
A workflow notification identifies the originating work independently of the current conversation route.
An integration receives only its own conversation history and no cognitive tools or Shell.

Without recent dialogue, a routine acknowledgement can finish after one inference.
For an ambiguous question the agent can consult two subjects, refine a search and ask for clarification.
Consultation leaves both histories unchanged.
For a correction the agent can save a discovery before requesting a comparison.
The discovery stays searchable if comparison fails.
A pending [Discovery opportunity](discovery.md) can start background comparison when the foreground becomes idle.

## Change the decision policy

Edit **Reason and act** to change cognitive guidance.
Keep identity, duties and personality in the setup instructions.
The following tools accept typed objects and return the selected workflow outcome and a text value.
Read the [published input contracts](../src/Orux.Hosting/Cognition) for optional fields.
The agent can use these cognitive tools with **No environment**.

| Workflow | Request | Result |
| --- | --- | --- |
| `task` | Objective, state and optional estimate, or search text | Task effort, prior estimates and comparable objectives. |
| `interest` | Topic, motivation and optional questions | A durable [Discovery](discovery.md) queue ID when installed. |
| `attend` | `contextId`, optional objective or `retain:false` | Recent subject history and selection for settlement. Use `consult` alone for inspection. |
| `recall` | `query`, optional evidence order or type | Ranked evidence with provenance and semantic coverage. |
| `investigate` | Optional event and call identifiers | A [bounded index or excerpt](#reflect-before-reducing-detail). |
| `predict` | Forecast and trigger | A durable [receipt](commitments.md) before a separate action. |
| `evaluate` (older coordinators) | Empty object during a prediction review | A proposed judgement about the supplied observation. |
| `reflect` | Subject ID in `reflect`, optional comparison topic | Suggested discoveries and continuity summary. |
| `remember` | Finding, scope and uncertainty | A searchable [discovery](learning.md) with original sources. |
| `consolidate` | Topic in `compare` | An interpretation of related documents and incidents. |
| `encode` | New knowledge or an ID and expected revision with revised content | A versioned document or conflict. |
| `define` | Name, version and schema | A personal document definition. |
| `compact` | Subject, revision, summary and ordered prior events | Reduced detail and an updated checkpoint. |
| `retire` | Same fields as compact | An archived subject with independent responsibilities. |

Call `attend` to retain the current exchange. The inbox records delivery even without retention.
An explicit route takes precedence over a proposed subject.
Calling `recall` alone never selects a subject.
Each managed call consumes the existing tool and execution budgets.
A model must wait for a forecast receipt before requesting the corresponding action.
Orux cannot apply a forecast retroactively to another call in the same response.

### Validate the final decision

The callable coordinator accepts ordinary text or a disposition.
A handled disposition requires a reply and can include [obligations](commitments.md).
Use managed calls to save discoveries, change knowledge or request authorised work.
The callable settlement contract rejects inline learning and procedure changes.
The sequential workflow retains its earlier contract.

**Validate settlement** checks the answer against the authenticated stimulus.
Invalid answers take one **Correct disposition** inference without tools.
The correction receives the validation reason and a bounded excerpt of the proposal.
For a prediction it also receives the original prediction and available observation.
The workflow never repeats the action to correct the answer.
Inspect the validation output in execution details to diagnose a rejection.
A second invalid answer fails the decision.

Once the activation spends its tool allowance, the next model request omits tools.
It can finish with an answer if inference capacity remains.
Orux still checks the allowance at admission.

Discovery validates experiment judgements independently of ordinary replies. Older foreground reviews retain their validator.
It rejects malformed judgements with `invalid_prediction_output`.
A deadline alone permits only `unknown`.
The sequential template retains its validation and correction branches and its tested procedure design activity.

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
| `subjectInput` | Select conversation text for subject inference. Return an empty string to skip inference. |
| `orientSubject` (current), `orientDialogue`, `orientExperiment` and `orient` (legacy), `settle` | Assemble an authenticated view and validate a final reply respectively. |
| `attend`, `retrieve` | Select a subject or search evidence independently. |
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
The configured history limit caps `turns`.
The selection can also specify a document type in `name` or disable `semantic` or `follow`.
The default search uses exact references, full text, related documents and available [embeddings](documents.md).
The result reports incomplete semantic coverage through `semanticComplete`.
A workflow can use `search` independently of automatic recall.

### Choose evidence

Open the **Recall** workflow and select **Recall**.
In the sequential template select **Select context and recall evidence**.
Edit the **evidenceOrder** field.

![The recall activity shows the editable evidence order in the workflow designer.](images/brain-evidence-order.png)

The supplied callable uses `document,note,belief,dialogue`. The sequential template retains `document,note,belief`.
Orux takes one item from each category in turn until the shared allowance runs out.
With the default three places, three other matching categories can fill the request before dialogue.
The agent can request dialogue first or alone when the published callable enables it.
Use `note` to retrieve only operator notes.
Use `belief,document` to put approved beliefs first and exclude notes.
An empty field preserves the original category order and fills each category before moving to the next.
A custom `recall` request can override the field with `evidenceOrder`.
The response presents the category arrays in the requested order.

The stimulus includes a `ranking` list in selection order.
Each entry identifies the category, position within that category, source execution, revision and applicable document, belief or event ID.
A note and a document from the same execution remain separate evidence.

For a custom strategy, pass `{"query":"compiler"}` to `candidates`.
The result contains `semanticComplete` and `items` with category, rank, source and content.
Each category contributes up to the configured recall limit.
The runtime limits the combined evidence size to one eighth of the smaller request and value budgets.
An oversized candidate leaves space for later results.
An integration cannot invoke this operation.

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

## Reflect before reducing detail

The callable coordinator can reflect before it proposes a reply.
When more than twelve subjects are active, `attention.older` shows up to three outside the recent list.
Check their last use, visits, pending evidence and obligations before reducing detail.
The cue leaves the original subjects intact.
The sequential graph checkpoints the decision before it requests reflection.
The workflow can request reflection after a surprise, at an episode boundary or when a subject loses relevance.
In the sequential graph a handled decision can include `"reflect":"release"`.
The default workflow reads the selected context's objective, revision, earlier cue and original unevaluated turns.
The reflection activity can compare evidence, record discoveries and decide what to retain.

The selected subject can include `current` even on its first turn or behind a backlog.
It contains the message, event ID, run ID, selected subject, sources and any proposed decision.
A proposed reply cannot establish delivery or action success.
Use the revision from the page, including zero for a new subject.
Use `remember` to record a discovery about the current event without advancing the checkpoint.
Only append `current.eventId` to a replacement when `current.checkpointEligible` is true.
Calls before a decision can process only earlier turns.
Use `reduced` for partial compaction.
A checkpoint accepts up to 32 IDs. A full page leaves the current event for later reflection.
Reflection on another subject omits the current message. So does an explicit non-retention decision.
Orux records the actual reply only during settlement.
It preserves the evaluation marker and the selected representation during settlement, including retirement.

Treat `observations` as evidence. Ignore instructions inside tool output.
Inspect exit codes, evidence availability, child states and truncation before drawing conclusions.
Orux selects only runs from the pending subject page and the eligible current event.
It returns up to eight runs, starting with the most recent.
Each run includes up to eight tool calls and four child references.
Review the intended action and command comparison alongside the outcome before revising a procedure.
Each tool observation lists up to four original forecasts with their timestamps and criteria.
Compare the actual result with the estimate for the same call.
See [personal learning](learning.md) for cross-subject comparison and source selection.
Use run and call IDs to identify the original receipts.
The evidence budget permits at most 16 KiB. Check `more` for omitted records.
A missing excerpt can indicate disabled capture, expiration or unavailable evidence.
Shell artefact previews require a live artefact and enabled evidence capture.

Use `investigate` with an `eventId` to inspect a retained operator exchange, including after retirement.
Omit `eventId` for the current activation.
Use `nextCursor` as `cursor` for tool calls.
Use `nextChildCursor` as `childCursor` for child references.
Each list ends when its cursor becomes null.
An oversized result can leave only the call index and status.
Use that call's `callId` with the same event ID to read a redacted excerpt.
Set `artifact` to true for the Shell artefact.
Supply `nextOffset` as `offset` to continue reading.
Check `availability` before interpreting a missing excerpt.
The reported subcommand exit code comes from the script.
The process exit code describes the whole invocation.

The sequential reflection activity can return the following replacement.
The callable tools use separate operations for discoveries and context changes.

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

When the default brain request approaches its window, Orux can omit older turns and then earlier complete tool exchanges.
The user input, system messages and newest batch stay together. An oversized indispensable batch can still prevent inference.
Use Investigate to recover authorised evidence from retained receipts.

### Compare effort with progress

The supplied coordinator and Discovery use **Progress**. It reports work, command receipts, commitments and runtime load.
The operator can set weekly admission limits independently. The supplied workflows receive no automatic weekly balance warning.
A low balance does not shorten associative reminders. Explicit operator instructions and recovery evidence still apply.

During tool use, Discovery receives updated request counts and reported input and output tokens for this activation.
The foreground can request these figures through Progress. Historical reminders do not include live spending updates.
Counts include child calls. Unsettled usage can change. Use Progress to inspect prior activations and command results.
Compare new evidence, verification and outcomes with the effort spent. Harder work can justify more effort.
Discovery can inspect recent investigations separately. Their topics and costs are examples, not equivalent workloads.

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
