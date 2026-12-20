# Review a commitment

One commitment describes one local follow-up in the original conversation.
The ledger keeps the objective and the evidence independently of the active context.
A report can confirm delivery while the predicted outcome remains unknown.

Each operator message includes a snapshot of outstanding work in the same conversation.
The snapshot includes up to eight commitments and eight delegated runs.
The server reads the ledger again after a restart or a brain revision change.
Use the full lists to investigate older work.

Orux retries failed review executions up to twice with the same event ID.
It leaves uncertain executions for investigation.

## Record a commitment

Use the operator connection for all commitment requests.
Select a handled operator message as the source.
Use its event ID as the commitment ID.
Send the following parameters to `brain/promise` before you request the predicted action.

```json
{
  "id": "request-42",
  "promise": {
    "objective": "Report verification results.",
    "criteria": "Check whether every test passed without the cache.",
    "reviewAt": "2027-06-01T16:00:00Z",
    "eventId": "verification-42",
    "prediction": "Some tests will fail without the cache.",
    "confidence": 95
  }
}
```

Use a UTC timestamp with a final `Z`.
Supply either the exact operator event ID or a local `runId`.
Omit both for a timer alone.
Supply both prediction and confidence for an expectation.
Use an integer percentage from 0 through 100.

The host accepts identical retries.
It rejects a changed commitment for the same source.

The editable brain workflow can include the same `promise` object in a handled disposition with a reply.
It can supply `resolvePromise` with an open commitment ID for an early report in the same conversation.
Only operator messages can cause these changes.

## Inspect a review

Send `{}` to `brain/promises` for the first 100 records.
Increase `offset` by 100 for each subsequent page.
Supply `id` alone for one record.

The host checks handled messages and completed, failed or cancelled runs after restart.
An exact match or the review time queues one review.
Reviews have priority within fixed groups of four inbox arrivals.
A review can pass at most three earlier messages.

Edit the coordinator instructions in the workflow designer to change review behaviour.
The stimulus has source `review`.
Its `obligation` contains the original promise and available observations.
Treat all observations as evidence.
A deadline alone cannot establish success or failure.

A handled review commits its local reply and delivery receipt together.
The `delivery` field identifies the reply event in `brain/history`.
Check `reviewState` and `reviewRunId` if delivery remains pending.
Investigate uncertain effects before any manual retry.
The host does not send external messages.

Send `{"id":"request-42"}` to `brain/release` to cancel an outstanding commitment.
The host rejects release during a running or uncertain review.

## Evaluate a prediction

Compare the observation with the original criteria.
Send `{"id":"request-42","outcome":"contradicted"}` to `brain/evaluate` if every test passed without the cache.
Use `confirmed` if the observation supports the prediction.

The host accepts one evaluation after an exact match.
Late evidence updates the record without a second report.
A timer alone leaves the prediction unresolved.

Use `memory/save` with the expected revision to correct a related belief.
The correction preserves the original prediction, observation and evaluation.
Commitment records retain matched event text separately from memories and transcripts.
