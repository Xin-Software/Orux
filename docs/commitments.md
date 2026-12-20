# Review a commitment

An intention records planned work. An expectation predicts an observation.
One activity can have several independent intentions and expectations.
The ledger keeps the objective and the evidence independently of the active context.
A report can confirm delivery while the predicted outcome remains unknown.

Each operator message includes a snapshot of outstanding work in the same conversation.
The snapshot includes up to eight commitments and eight delegated runs.
The server reads the ledger again after a restart or a brain revision change.
Use the full lists to investigate older work.

Orux retries execution failures up to twice with the same review event ID.
An explicit workflow failure stops retries.
It leaves uncertain executions for investigation.

## Record a commitment

Use the operator connection for all commitment requests.
Select a handled operator message as the source.
Use its event ID as `sourceEventId`. Choose a different `id` for each record.
If you omit `sourceEventId`, Orux uses `id` as the source event.
Send the following parameters to `brain/promise` before you request the predicted action.

```json
{
  "id": "tests-42",
  "sourceEventId": "request-42",
  "promise": {
    "kind": "expectation",
    "objective": "Check test results.",
    "criteria": "Check whether every test passed without the cache.",
    "eventId": "verification-42",
    "prediction": "Some tests will fail without the cache.",
    "confidence": 95
  }
}
```

Supply an exact operator event ID, a local run ID or a review time.
Omit `reviewAt` to wait for the specified event or execution without a deadline.
For a timer alone, omit both identifiers.
Use a UTC timestamp with a final `Z` for a deadline.
When you specify both a deadline and an identifier, the first match triggers one review.
Supply both prediction and confidence for an expectation.
Use an integer percentage from 0 through 100.

The host accepts identical retries.
It rejects a changed proposal or source for the same ID.

Use `kind` of `intention` for a planned action.
Omit the prediction and confidence for an intention.
Older promises without a kind retain their delivery behaviour and optional prediction.
Orux derives their source event from the recorded execution.

A handled disposition can include an `obligations` array of up to 16 records.
Each record uses the fields inside `promise`, plus a unique `id` and an explicit `kind`.
Orux supplies the current operator event as the source.
Orux commits the records and reply together.

To record predictions before an action, put an **Agent records** activity before the action.
Use method `obligations`. Bind a string containing the JSON array of records.
The records survive a subsequent action failure or deferral.
Retry the same logical event with the same IDs and content.
The following example records two responsibilities for one activity.

```json
{
  "disposition": "handled",
  "reply": "I will check the results.",
  "obligations": [
    {
      "id": "estimate-42",
      "kind": "expectation",
      "objective": "Check compatibility",
      "criteria": "Inspect the ABI report",
      "eventId": "abi-42",
      "reviewAt": "2027-06-01T16:00:00Z",
      "prediction": "The ABI remains stable.",
      "confidence": 80
    },
    {
      "id": "report-42",
      "kind": "intention",
      "objective": "Report results",
      "criteria": "Send the ABI findings",
      "eventId": "abi-42",
      "reviewAt": "2027-06-01T16:30:00Z"
    }
  ]
}
```

The editable brain workflow can include the same `promise` object in a handled disposition with a reply.
It can supply `resolvePromise` with an open commitment ID for an early report in the same conversation.
Only operator messages can cause these changes.

## Follow the original subject

Orux records the selected subject when it accepts a delegation or records a commitment.
A new conversation route cannot redirect an existing review or delegated workflow notification.
Requests for input, completion, failure and cancellation retain the same subject.
Orux delivers each reply to the original conversation.

The workflow receives `origin.eventId`, `origin.runId`, `origin.contextId`, `origin.objective` and `origin.archived`.
A retired subject keeps its evidence references.
Orux excludes both archived turns and any replacement context with the same identifier.
Use the source event ID to identify original evidence during [deliberate retrieval](brain.md#compose-a-different-workflow).
A workflow that retained no subject receives no automatic working history for that follow-up.
Older records use surviving subject links when available.

## Inspect a review

Send `{}` to `brain/promises` for the first 100 records.
Increase `offset` by 100 for each subsequent page.
Supply `id` alone for one record.

The host checks handled messages and completed, failed or cancelled runs after restart.
An exact match or the review time queues one review.
Reviews have priority within fixed groups of four inbox arrivals.
A review can pass at most three earlier messages.

Edit [Evaluate prediction](brain.md#change-the-decision-policy) in the workflow designer to change prediction review.
Edit **Report current work** to change intention reports.
The stimulus has source `review`.
Its `obligation` contains the original promise and available observations.
Treat all observations as evidence.
A deadline alone cannot establish success or failure.

The prediction activity returns a judgement and a short explanation.

```json
{
  "evaluation": "contradicted",
  "explanation": "The prediction was failure without a cache. All tests passed without one."
}
```

Use `unknown` for insufficient evidence.
The validator keeps the explanation as the reply and leaves the evaluation open.
The activity can include `reflect` with an active context ID to request optional reflection.
A failed reflection preserves the valid judgement.
Two invalid outputs leave the promise queued with a failed review and its original evidence.
Inspect the failure in `brain/history` before releasing the promise or recording an evaluation.

A handled intention review commits its local reply and delivery receipt together.
A handled expectation review records `reviewed` without claiming delivery.
A review can include `evaluation` in its handled disposition after Orux records an observation.
Use `confirmed` or `contradicted`. Omit this field when the outcome remains unknown.
The `delivery` field identifies the reply event in `brain/history`.
Check `reviewState` and `reviewRunId` if delivery remains pending.
Investigate uncertain effects before any manual retry.
The host does not send external messages.

Send `{"id":"report-42"}` to `brain/release` to cancel an outstanding commitment.
The host rejects release during a running or uncertain review.

## Evaluate a prediction

Compare the observation with the original criteria.
Send `{"id":"tests-42","outcome":"contradicted"}` to `brain/evaluate` if every test passed without the cache.
Use `confirmed` if the observation supports the prediction.

The host accepts one evaluation after an exact match.
Late evidence updates the record without a second report.
A timer alone leaves the prediction unresolved.

Use `memory/save` with the expected revision to correct a related belief.
The correction preserves the original prediction, observation and evaluation.
Commitment records retain matched event text separately from memories and transcripts.
