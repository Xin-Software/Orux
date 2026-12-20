# Review proposed beliefs

The [brain workflow](brain.md#learn-from-experience) can learn personal documents independently.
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
Beliefs use the remaining recall allowance after memories and documents.
The workflow receives beliefs as evidence. Approval cannot publish procedures or change permissions.
