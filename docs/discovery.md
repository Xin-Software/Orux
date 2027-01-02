# Let the agent learn between conversations

**Discovery** is a second editable workflow for the same agent.
The supplied workflow maintains the same memory graph as the foreground.
[Explore](explore.md) is a callable workflow for consulting approved references.

The [foreground](brain.md) can answer an operator without waiting for Discovery.
Automatic review groups eligible operator exchanges into batches of eight.
An empty Discovery queue causes no model requests.

Discovery uses the same [editable context manager](brain.md#manage-inference-context) as the foreground by default.
Each layer pins its own revision and starts with its own Context.

## Adopt Discovery

The web client enables **Learn in the background** during [brain setup](operations.md#set-up-the-brain) by default.
This starts automatic review with an hourly allowance of 24 model requests. Upgrades preserve the existing configuration.

If you skipped background learning, follow the [operator instructions](discovery-ui.md) to install, review and resume the workflow.
Installation publishes missing dependencies and pins the background workflow in a separate protected session.
Separate installation leaves processing paused. Review the grants, models and instructions before enabling inference.

![Review the background workflow and hourly limit.](images/discovery-limits.png)

The operator CLI accepts the same controls. Install the workflow and check its configuration.

```sh
python3 clients/orux.py brain/discovery-install '{"hourly":24}'
python3 clients/orux.py brain/discovery
```

After review, resume processing and inspect usage.

```sh
python3 clients/orux.py brain/discovery-control '{"action":"resume"}'
python3 clients/orux.py brain/resources '{"layer":"discovery"}'
```

[Experiment reviews](commitments.md#inspect-a-review) can wait in the queue before installation or while processing is paused.
They require a revision with **Route experiment**. This branch evaluates the prediction without tools.
Normal Discovery still decides whether a retained experience warrants further investigation.

The supplied workflow uses the foreground model settings at installation.
A restricted model alias must permit the selected Discovery workflow.
Edit the background graph or replace its callable bindings to change those settings independently.
Use a separate workflow ID when you want to keep a customised dependency unchanged.
Pin a reviewed publication through **Workflow and limits**.
Existing executions keep their original workflow and session.
To roll back, pause processing and select the earlier exact revision.
Review its permissions before resuming. Personal knowledge and obligations remain intact.

Use automatic intake with the supplied coordinator. It has no `interest` tool.
For agent intake, add the pinned `interest` tool to a custom coordinator.

## Choose who starts an investigation

New Discovery installations use **Automatic review**. Upgrades and reinstalls preserve the selected intake.
An operator must still install and resume Discovery. Each dispatched assessment can consume inference even when nothing merits storage.
Check the hourly allowance before resuming. To adopt automatic review on a previous agent-led installation, select **Automatic review**.
Select **Discovery intake** under **Workflow and limits** or use the operator client.

```sh
python3 clients/orux.py brain/discovery-control '{"action":"agent"}'
python3 clients/orux.py brain/discovery-control '{"action":"automatic"}'
```

Changing intake preserves active and queued items. Pause separately to stop new dispatches.
Review the coordinator and its Interest binding before switching. Publish the new Interest revision to enable assessment fields.

With agent intake, the coordinator must request an investigation through Interest.
Deliberate predictions retain their separate review process.
An investigation receives the requesting event and its effort under `originEffort`.

## Automatic intake

Automatic intake adds the first three triggers below. Both modes support Interest and deliberate predictions.
The foreground can finish without calling a learning tool.
Settlement records each eligible exchange in the memory graph, even when Discovery is off.
Automatic intake queues a review when eight eligible exchanges accumulate.
Discovery can leave the graph unchanged.

| Reason | Evidence available to Discovery |
| --- | --- |
| `experience` | Eight eligible local exchanges, their memory IDs, bounded message and tool excerpts, related memories and retrieval counts. |
| `observation` | A contradiction or late review for a retained originating experience. The original review and prediction remain independent. |
| `finding` | A newly saved foreground discovery, pinned by ID and revision. Forgetting or replacing the document invalidates that cue. |
| `prediction` | A [deliberate experiment](commitments.md#inspect-a-review), its criteria and any available observation. |
| `interest` | A topic, motivation and optional questions. A background item can request one related follow-up. |

Orux skips explicitly routed exchanges and turns that the operator excluded.
Revising an operator note also removes its exchange from review.
Each review keeps its original membership. Later exchanges cannot enter that review.
The supplied workflow uses **Recall** and **Encode** to inspect and maintain graph memories.
Graph access requires an active experience window. Its last exchange sets the upper limit for source sequences.
Orux protects original exchanges and rolling conversation summaries from edits and retirement.

Custom workflows can bind **Investigate** to inspect an authorised receipt.
Discovery has no command environment. Nested calls cannot acquire Shell, delegation, publication or approval rights.

## Review memory relationships

Custom workflows can use `discoveryGraph` and the [Relate workflow](../src/Orux.Hosting/Cognition/relate.json) to review links between exchanges.

The graph includes the origin and earlier turns from the same conversation and route.
It prioritises the origin and direct links. It can then include one older term match before filling the remaining places with recent turns.
The match uses the attention score against the origin message.
It need not have an existing link. Discovery can review the evidence and propose a relationship through Relate.
Later exchanges cannot enter the original review through this match. No new investigation starts just because two messages match.
The history setting controls the count, up to eight turns.
Each excerpt contains up to 384 message characters and 256 reply characters.
Orux omits the graph when the origin is unavailable or fewer than two turns qualify.
Excluded exchanges and exchanges with revised or forgotten operator notes cannot participate.
Discovery cannot use Recall to search arbitrary conversations.

When an eligible review ends on a four-exchange boundary, `graph.block` supplies excerpts from that block.
The same access checks apply. Only `graph.turns` defines the endpoints available to Relate.

Use event IDs from `graph.turns`. Read the direction and origin of links in `graph.edges`.
For example, this request revises a tentative link after comparing two decisions.

```json
{
  "newer": "release-b",
  "older": "release-a",
  "previous": "related",
  "kind": "supersedes",
  "expectedRevision": 1,
  "evidence": ["release-a", "release-b"],
  "confidence": 95,
  "basis": "The operator changed the release channel from beta to stable for this build."
}
```

- Use the higher sequence number as `newer`.
- Use `previous: "none"` to create a link. Other choices are `related`, `supports`, `contradicts` and `supersedes`.
- Repeat the current kind to confirm an inference. Use `kind: "none"` to withdraw a link.
- Review the scope of each change. A correction can apply to only part of an exchange.
- Use Recall and Encode for links between personal documents. Supply the current document revision when editing.

Check `graph.history` for the three most recent Discovery reviews per visible pair, including withdrawals.
Use the latest revision as `expectedRevision`. Use zero for a pair without reviews, including a new heuristic link.
A withdrawn link has no active kind but keeps its revision.

Cite one to eight distinct event IDs from the current graph. Give a factual explanation within 256 characters.
Record confidence in the proposed change as an integer from 0 to 100.
The score represents the agent's judgement. Orux does not calibrate it or use it to grant authority.
An assistant echo or another review of the same event adds no independent evidence.
If any citation falls outside the current view, Orux hides all citations, the explanation and confidence for that revision.

Orux checks eligibility, the previous kind and the expected revision at write time. Operator decisions protect the entire pair.
Each opportunity can change a pair once. Orux records the transition and run in the same transaction.
A later opportunity can reconsider it. The change survives a restart and does not start a new opportunity.
Check `progress.relationships` for the number of recorded changes. Foreground Recall identifies Discovery links by their origin.

For an existing installation, review and publish Relate with the `reviewLink` method and its updated schema.
Bind this revision to Discovery. Pinned `relate` calls retain their original inputs.
Older receipts receive revision numbers in insertion order. Missing assessments stay unknown.
Update Orient to use `discoveryGraph`. Review the additional excerpts and the **Reason and act** instructions.
Publish and activate the reviewed Discovery revision. Workflows that already use `discoveryGraph` receive the history field on upgrade.
Agent intake still requires an explicit interest. Automatic intake can spend requests reviewing inferred corrections.

## Control attention and follow-ups

A custom foreground workflow can request background work with this `interest` input.

```json
{"topic":"Drain protocol","motivation":"Check the next maintenance window","questions":["Which edition specifies the timeout?"]}
```

A successful request returns an item ID. It does not promise a conclusion.
Each origin can raise one primary interest. Each background item can request one related interest.
A related item can continue the investigation. Orux rejects conflicting reuse and repeated topics under the same origin.
Each tangent has its own admission. It inherits the original item's seven-day expiry.
The scheduler checks expiry before dispatch.
Expiry leaves source records and time-based obligations unchanged.

### Assess an opportunity

Supply an optional decision. Use `discover` to request investigation or `defer` to retain the assessment for later.
Use `dismiss` to decline or `resolve` after addressing the issue directly.
Those three alternatives record a dormant item. Recording a resolution does not change knowledge.
Without a decision, the original priority rules apply.

```json
{"topic":"Build delays","opportunity":"cold-build","decision":"discover","motivation":"Repeated delays affect every release. Investigate reuse.","estimateTokens":8000,"investmentTokens":15000}
```

The estimate describes likely effort. The investment expresses how much the investigation currently seems worth.
Both figures guide reasoning. Neither reserves tokens or changes enforcement.
Discovery can use Budget to compare cumulative usage with the remaining benefit.
Stop early, change direction or reconsider the investment as evidence changes.

`interest` also accepts an optional `opportunity` name and `priority`.
The agent can record an assessment without asking for another activation.

```json
{"topic":"Monthly builds","opportunity":"Build friction","motivation":"Two manual steps cost 30 seconds monthly.","priority":"dormant"}
```

A dormant item finishes without dispatch. Later incidents can use the same opportunity name.
For daily builds the agent might request research with `priority` set to `high`.
Foreground interests stay staged until the operator turn finishes with a handled decision.
Failed, ignored and uncertain turns discard staged interests. Deferred turns retain them for settlement.
A successful Discovery decision or a saved Discovery deferral releases its follow-up.
Both layers use the same opportunity name to supersede older unclaimed requests.
Earlier requests retain their evidence and show `superseded_assessment`.
A new dormant assessment withdraws that pending work.
An active investigation, a continuation and an independent obligation keep their own lifecycle.
Discovery sees four recent groups with their latest assessments and counts of distinct originating events.
With recall enabled, both layers can search older assessments by including the opportunity name in a Recall query.
Use the name alone or part of it. Exact names rank first, followed by recent matches.
Repeated requests and tangents from one event contribute one origin.
Distinct reports may concern the same incident. Check the evidence before treating them as independent.
The operator can inspect the group and priority in `brain/discovery`.

The scheduler favours high over normal and normal over low. Omitted priority means normal.
After an hour eligible items take precedence in due order.
Priority affects Discovery ordering only. It cannot override operator work, spending limits or permissions.

Existing pins retain their original input fields. Review the updated Interest contract before publishing and rebinding its new revision.
Review Discovery instructions separately. No update changes existing assessments automatically.

Custom Discovery workflows can call `signal` with a document ID, its read revision and a short relevance explanation.
The document must cite evidence. Each item can record one signal.
Orux prevents duplicate signals for the same document revision.
The signal records progress for recovery. It does not notify the foreground or start inference.

## Diagnose interrupted work

![Review the item, execution and direct resource charges.](images/discovery-queue.png)

Orux admits one background item at a time when foreground work permits.
New installations start with a [throttle](resources.md) of 24 model requests per rolling hour.
Removing the throttle leaves weekly spending and execution limits in force.
Use `brain/discovery-control` with `{"action":"unthrottle"}` to remove only the hourly limit.
The status then reports `hourly: null`. Reinstallation preserves the current setting unless you explicitly specify another limit.
Set the hourly limit to zero to prevent further model requests.
Pausing stops new claims. Current executions can finish.
When 256 items are ready, Orux records further opportunities as `backlog` under the database size limit.
The scheduler checks one eligible item at a time, oldest due time first.
The cumulative `overflow` count includes these opportunities. A previously dropped opportunity has no recoverable queue entry.
Orux isolates uncertain executions in their original sessions. They do not block unrelated items.

Return ordinary text to finish. The result stays internal.
To defer, return `{"disposition":"deferred","reason":"Await the next edition","wake":"2030-01-01T10:00:00Z"}`.
Use a future UTC timestamp.
Use the reason for a short checkpoint, including what remains to do.
A successful deferral releases any staged follow-up and starts a new continuation at the requested wake.
The item retains its ID. Its `activation` changes. The workflow receives the checkpoint in `previous`.
The `progress` field identifies up to eight current document revisions, a signal and a follow-up.
Use these references to avoid repeating completed effects.
Failed or uncertain runs discard speculative follow-ups.

The `attempts` count includes all admissions. Only failures consume the three-attempt recovery allowance.
A successful defer resets that allowance. Automatic retries wait 30 seconds, then 60 seconds.
An hourly capacity wait keeps progress until capacity returns. A weekly rejection schedules the next weekly reset.
The operator can inspect or discard waiting items without inference.
Orux checks durable learning receipts, follow-ups and signals before repeating work.
It leaves uncertain runs for investigation. Never retry an external action to repair learning.

Use [Discovery controls](discovery-ui.md) to examine each execution before retrying or discarding an item.
Discarding a blocked item releases its original session. It cannot undo an earlier write.
For an edited installation, retry installation only after resolving conflicting workflow names or incompatible contracts.
