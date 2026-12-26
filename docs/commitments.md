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

## Forecast a command or a delegated task

An operator activation with [Brain Shell](brain.md#control-command-access) can record a prediction before a consequential action.
The callable **Predict** workflow accepts the same estimate fields as the CLI.
Use `target: "shell"` for the next Shell call in this activation.
Use `target: "delegate"` for the next independent workflow admission.
Supply `key` for a scoped CLI delegation.
For other forecasts, replace `target` with an exact `eventId`, `runId` or UTC `reviewAt`.
These triggers work without Shell.

When a personal procedure informs an action forecast, optionally include the exact revision in **Predict**.

```json
{
  "id": "atlas-build-42",
  "objective": "Build Atlas",
  "criteria": "Client generation and compilation complete with exit code zero",
  "prediction": "The repository script regenerates the missing sources and the build succeeds",
  "confidence": 85,
  "target": "shell",
  "procedure": {"id": "REPLACE_WITH_DOCUMENT_ID", "revision": 2}
}
```

Use a current, active procedure presented or read during this activation.
The procedure must match the execution profile and have no active challenge.
An invalid reference returns `procedure_unavailable`. Check the current evidence before submitting a new prediction.
Omit the reference for independent predictions and event, run or time triggers.

The forecast stores the reference without copying the procedure or granting edit rights.
Inspect `promise.procedure` alongside the actual action and observation.
The link records the agent's stated reasoning. It cannot prove which action the agent took.

### Separate expected and desired outcomes

Use `prediction` for the likely result. Optionally give `desiredOutcome` up to 512 characters.
For example, you might expect a build to need a retry and prefer that it succeeds immediately.
The review confirms the prediction if the retry occurs. The preference does not affect the accuracy judgement.

The reviewer can set `improvement` to true when observed evidence warrants investigation.
Explain the opportunity in `explanation`. A deadline alone provides no evidence.
For a retained episode, enabled Discovery can then consider the gap even when the prediction was accurate.
Discovery receives the review and a bounded explanation. It can decide that further work has little value.

### Describe an intended action

For action forecasts, use `intention` to describe the chosen action and decisive arguments.
Use `prediction` for the expected outcome. The receipt echoes both when you supply an intention.
Keep secrets out of these fields.

Before a separate Shell call, callable Predict also accepts an optional `intendedCommand`.
Only supply non-sensitive commands. Normal tool argument retention applies.
The comparison table stores a digest. Orux never executes the forecast text.
The next admitted Shell command can differ freely.
Inspect `action.commandComparison` for `same`, `different` or null when no comparison exists.
The comparison uses exact text, including whitespace. Admission alone does not prove execution.
Check the observed result separately. An untested plan can remain unknown.

For the CLI, use one Shell call for the forecast and the action.
Chain them with `&&` so a rejected forecast stops the action.
Use a fresh prediction ID for each independent estimate.

```sh
orux predict '{"id":"build-42","objective":"Build","criteria":"Exit zero","prediction":"Build succeeds","confidence":90}' >/dev/null && python3 build.py
```

Orux commits the forecast before the client returns.
The Shell receipt supplies the call ID, exit code and any process error.
Predict the outcome of the entire remaining command.
An interrupted command can leave an uncertain action with no conclusive observation.
Inspect its receipt before retrying.

Use `target: "effect"` to forecast one step in a longer command.
Report its status from the same call before you run diagnostics.

```sh
orux predict '{"id":"compile","target":"effect","objective":"Compile","criteria":"Exit zero","prediction":"Success","confidence":90}' || exit 1
python3 build.py
code=$?
orux observe '{"id":"compile","exitCode":'"$code"'}' || exit 1
python3 diagnostics.py
```

Python uses `orux.request("observe", id="compile", exitCode=code)`.
The observation marks this status as `reported: true`.
The command supplies it. The process receipt independently records the entire invocation.
A missing report stays unresolved. A conflicting or cross-call report fails.

For [independent work](environments.md#delegate-from-shell), include the delegation key before submitting the request.
Replace `VERSION` with a permitted revision.

```python
import orux

orux.request("predict", id="check-42", key="review", objective="Check the build",
             prediction="Review succeeds", criteria="Completed review", confidence=75)
receipt = orux.request("delegate", key="review", workflow="review",
                       version="VERSION", input={"value": "Check the build"})
```

The runtime binds the key to this parent run and checks the admission receipt.
A forecast after admission fails.
Check `action.runId` and `action.state` in `brain/promises` for the child and its current status.
A `not_admitted` observation means this attempt did not start a task.
A retry can reuse the logical key with a fresh forecast ID.
An accepted retry leaves the rejected attempt intact.
An upgrade preserves previous observations and links older forecasts to available receipts.
Older records cannot reconstruct separate attempts that shared a key.
This observation cannot prove that the task failed.
Discovery compares the observed result with the deliberate forecast.
For routine work, Discovery can compare similar past outcomes and effort without creating a forecast.
See [historical expectations](learning.md#historical-expectations).

## Inspect a review

Send `{}` to `brain/promises` for the first 100 records.
Increase `offset` by 100 for each subsequent page.
Supply `id` alone for one record.

The host checks handled messages and completed, failed or cancelled runs after restart.
An exact match or the review time queues one review.
For [deliberate experiments](brain.md#deliberate-experiments), inspect `reviewState` and `reviewRunId`.
The state `background` means the review belongs to Discovery. Check `brain/discovery` for queue status.
The review waits for a compatible, active Discovery workflow. It sends no user message.
Late evidence after an unknown result can trigger a separate reconsideration.

The following scheduling rules apply to foreground reports and older reviews.
Operator messages and due reviews take precedence over other internal events and integrations.
Orux groups consecutive inbox entries in fours. Reviews and reconsiderations precede operator messages within each group.
A review can pass at most three earlier operator messages.
Orux preserves arrival order within each class.
After five minutes, waiting messages take precedence in arrival order to prevent starvation. Already running activations retain their execution.
Inspect `held.reviewsAtRisk` through `brain/budget` when weekly operating capacity runs out.

Edit **Evaluate experiment** in Discovery to change the background judgement.
The stimulus has source `discovery` and stage `prediction`. The inference has no tools.
For foreground reports, edit [Reason and act](brain.md#change-the-decision-policy) to change the final judgement and report policy.
Older callable revisions can still use **Evaluate**.
The sequential template uses **Evaluate prediction** and **Report current work**.
The foreground review stimulus has source `review`.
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
In the sequential template the activity can include `reflect` with an active context ID to request optional reflection.
A failed reflection preserves the valid judgement.
Discovery permits one correction without tools per attempt. Inspect failed attempts in `brain/discovery`.
A malformed judgement cannot settle the experiment.
In the sequential graph two invalid outputs leave the promise queued with a failed review and its original evidence.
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
A manual evaluation discards a pending background review. Resolve any running or uncertain review first.

The host accepts one evaluation after an exact match.
A new matching observation after a deadline report triggers one internal reconsideration.
The original delivery and review remain intact.
Check `reconsiderationState` and `reconsiderationRunId` for the internal result.
In **Brain**, expand **Promises**.
Open **Internal review execution** to inspect the evidence and judgement.
Select **Withdraw prediction** to stop an unresolved forecast after the original delivery.

![The Promises card shows the first report, a late observation and the internal review.](images/brain-late-review.png)

The conversation history excludes the internal judgement.
A release can withdraw an unresolved prediction after delivery without erasing that delivery.
Observations already stored before an upgrade require manual evaluation if their review remains unresolved.
A timer alone leaves the prediction unresolved.

Use `memory/save` with the expected revision to correct a related belief.
The correction preserves the original prediction, observation and evaluation.
Commitment records retain matched event text separately from memories and transcripts.
