# Learn from experience

## Let the agent choose what to learn

An experience records an observation or an execution outcome.
A discovery records an interpretation, its scope and its uncertainty.
The [Discovery workflow](discovery.md) can form that interpretation later, after the foreground settles.
Knowledge expresses the agent's current understanding.
A procedure applies that understanding.

The supplied coordinator can answer directly or call any permitted cognitive workflow.
Its tools work without Shell.
Edit **Remember** to change how the agent saves a discovery.
Edit **Consolidate** to change how it compares evidence.
Edit **Encode** to change how it stores a conclusion.
See [brain setup and upgrades](brain.md) before adopting these workflows on an existing installation.

![The coordinator and its callable tools in the workflow designer.](images/brain-callable.png)

### Save a discovery

For example, **Remember** accepts this request.

```json
{
  "finding": "Zephyr rejected automatic selection. Explicit profile za8210f worked.",
  "scope": "Zephyr on the west installation",
  "uncertainty": "Only one installation tested."
}
```

Orux stores a personal `orux.discovery` document in the same transaction as its learning receipt.
The discovery becomes searchable immediately.
A failed comparison leaves it intact.
A retry of the same managed invocation cannot recreate a forgotten document.
Contrary interpretations can coexist.

Orientation can show up to four discovery IDs, revisions and scopes.
It checks current links from learned conclusions before limiting the list of unresolved discoveries.
The recall limit also applies.
Use recall to search older discoveries.

A discovery cites the current event when you omit `sources` or supply an empty list.
Supply `sources` to select up to 32 event IDs.
Orux accepts retained operator episodes, the current event and original evidence from linked documents.
Saving a finding does not advance the ordered reflection checkpoint.
A proposed action in the current turn does not establish success.
Inspect the execution receipt before recording its outcome.

### Compare and revise

**Recall** retrieves personal documents by query.
**Consolidate** accepts a topic such as `{"compare":"Zephyr"}` and proposes a conclusion.
The coordinator chooses whether to store the conclusion.
No idle timer starts a comparison.

**Encode** uses the same three fields as **Remember** for standard `orux.knowledge` documents.
Supply `links` to relate a conclusion to discoveries.
Replace each example ID with the document ID from recall.

```json
{
  "finding": "Check the installed version before selecting a profile.",
  "scope": "Zephyr",
  "uncertainty": "The two sites have different versions.",
  "links": [
    {"kind":"supports","id":"west-document-id"},
    {"kind":"contradicts","id":"east-document-id"}
  ]
}
```

Orux checks the linked revisions against the documents this activation read.
Linked documents supply their original evidence by default.
Comparing the same report twice adds no independent evidence.
A conclusion can also `supersede` an earlier document with a `supersedes` link.

For a revision, include `id` and `expectedRevision` from the latest read.
An unread or stale revision returns `document_conflict`.
Orux includes the current record when the recall budget permits.
Reconsider the edit before trying again.
Omit `links` to retain existing relationships.
Supply `links: []` to clear them.
Read earlier versions through [document operations](documents.md).

**Define** accepts a personal document name, version and supported JSON Schema.
Use **Encode** with `name`, `version` and `payload` for the new structure.
Orux creates the standard types on first use.
Reserve `orux.discovery` and `orux.knowledge` for the supplied operations.
Existing operator definitions remain protected.
A name collision with an incompatible schema returns `protected_definition`.
Use a separate name and custom structure if the installation already uses that name.

### Run a comparison independently

Use **Agent records** with method `compare` to select the evidence.
Pass the result to a [Delegate workflow](workflow-invocation.md) activity.
Pin a workflow with **Managed Inference** and **Return**.
Limit its grants to the required model and provider.
Give the child no command environment.
It can propose a conclusion while the coordinator handles another conversation.
The child cannot use the parent's record operations.

Check the child receipt on completion.
Recall the target document again before saving a proposal.
Use the revision from the comparison when checking for a concurrent change.
If the document changed, reconsider the proposal against the new evidence.
The test in [personal_learning.py](../tests/personal_learning.py) exercises this arrangement.

### Use the earlier sequential workflow

The earlier sequential template can discover and update personal lessons without an operator selecting events.
Edit **Reason and act** to change when it requests a comparison.
Edit **Reflect and consolidate** to change how it interprets the evidence.

![The designer shows separate activities for reasoning and reflection.](images/brain-reflection.png)

For example, the agent can request a comparison after it corrects a packaging failure.

```json
{
  "disposition": "handled",
  "reply": "The second attempt succeeded.",
  "reflect": "package-2",
  "compare": "Zephyr"
}
```

Use the selected subject ID for `reflect`.
Use a search phrase of up to 128 characters for `compare`.
The [history operation](brain.md#reflect-before-reducing-detail) receives this request after the workflow checkpoints the decision.
The operator does not need to trigger a separate comparison.
An idle inbox starts no comparison.

The comparison retrieves matching personal discoveries and retained operator exchanges across subjects.
It can inspect archived evidence deliberately.
Each group contains up to eight entries, subject to the configured recall limit.
A zero recall limit disables this search.
Orux searches the latest 128 retained episodes for the phrase.
It also follows up to 64 original references from matching documents.
The document budget is at most 8 KiB.
Orux skips oversized documents and continues checking smaller matches.
The comparison supplies excerpts and stable event and run IDs.

Check the original evidence before counting independent incidents.
Orux returns each matched event once.
Identical messages can describe separate runs with different results.
Use execution and incident references to identify repeated reports.
Leave independence unresolved when the evidence cannot establish it.
Two summaries of one run provide one observation.
A repeated report can refer to an earlier incident even when the wording changes.
Consider consequence separately from surprise.
An expected loss of data can matter more than an unexpected timing improvement.

The reflection result can update a [personal document](brain.md#learn-from-experience).
Use `sources` on an individual discovery to select up to 32 original event IDs.
Include at least one event from the current checkpoint.
Keep comparison references out of the ordered checkpoint list.
Orux retains the last 64 distinct evidence references on the latest revision.
Earlier revisions retain their evidence until the operator forgets the document.
Preserve contrary observations and uncertainty when revising the guidance.

The next relevant decision can retrieve the document through normal recall.
Retirement clears working history for reuse of a subject ID.
It preserves personal documents, obligations and execution records.
Personal guidance cannot grant permissions or approve an operator belief.

## Review operator proposals

Use the operator API to compare related experiences across conversations.
The operator selects the evidence and decides whether to accept each conclusion.
Integration grants cannot request a comparison or recall these beliefs.

## Select evidence

Send this request body to `brain/consolidate`.

```json
{"topic":"build","events":["warm","cold"]}
```

Use a topic with 1 to 64 printable ASCII characters without spaces.
Orux treats topic names as case-insensitive.
Include two to eight distinct event IDs from completed operator conversations.
Choose independent observations. Two reports about one incident can have different event IDs.

The active brain workflow receives a stimulus with source `consolidation`.
The message contains the topic.
Each entry in `experiences` identifies the event, context, source run and time.
It includes an excerpt and any prediction, confidence, observation excerpt and evaluation.
Orux derives each excerpt from the original event. A new summary cannot add another event.

New installations include consolidation instructions in the editable brain.
For an older workflow, update the instructions before use.
Ask the workflow to compare the evidence and identify contrary events.
Require a JSON reply like this one.

```json
{"belief":"The build can pass without a cache.","opposed":["warm"]}
```

Limit the belief to 512 characters.
Include only selected event IDs in `opposed`.
A failed comparison preserves the evidence for another attempt.

## Decide whether to use a belief

Send `{"topic":"build"}` to `brain/beliefs`.
The service returns up to 32 records, newest first. Use `offset` for older records.
Wait until the state changes from `pending` to `candidate`.
Check the source events and contrary evidence before approval.

Send the following fields to `brain/review-belief`.
Replace the example ID with the candidate ID.

```json
{"topic":"build","id":"0fc2faa90cfa4bb181c9c3463ccedcff","decision":"approve"}
```

Use `reject` to discard the proposal from consideration.
Approval supersedes the previous belief for that topic and preserves its history.
Each subsequent comparison needs at least one new event for that topic.

The brain recalls approved beliefs when the message contains the topic, ignoring ASCII case.
The [editable evidence order](brain.md#choose-evidence) controls how beliefs compete with other sources.
The workflow receives beliefs as evidence. Approval cannot publish procedures or change permissions.
