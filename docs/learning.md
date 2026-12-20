# Learn from experience

## Let the workflow compare experiences

The default brain can discover and update personal lessons without an operator selecting events.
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
