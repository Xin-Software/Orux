# Let the agent learn between conversations

**Discovery** is a second editable workflow for the same agent.
An individual **discovery** is a personal document that records a finding.
[Explore](explore.md) is a callable workflow for consulting approved references.

The [foreground](brain.md) can answer an operator without waiting for Discovery.
A routine response without retention, a finding or an interest creates no background job.
An empty Discovery queue causes no model requests.

## Adopt Discovery

Follow the [operator instructions](discovery-ui.md) to install, review and resume the workflow.
An upgrade leaves Discovery unconfigured. A new installation also requires explicit adoption.
Installation publishes missing dependencies and pins the background workflow in a separate protected session.
It leaves processing paused. Review the grants, models and instructions before enabling inference.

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

Installation does not queue earlier experiences. Raise an interest to revisit older findings.

The supplied workflow uses the foreground model settings at installation.
A restricted model alias must permit `orux-discovery`, `explore`, `reflect` and `consolidate`.
Edit the background graph or replace its callable bindings to change those settings independently.
Use a separate workflow ID when you want to keep a customised dependency unchanged.
Pin a reviewed publication through **Workflow and limits**.
Existing executions keep their original workflow and session.
To roll back, pause processing and select the earlier exact revision.
Review its permissions before resuming. Personal knowledge and obligations remain intact.

An older foreground can supply retained experiences without adopting a new coordinator.
To let it raise interests, [adopt the current callable template](brain.md#upgrade-or-roll-back) or add the pinned `interest` tool.
Existing coordinator edits, active sessions and grants stay in place until you change them.

Allow space for new ledger tables and indexes before upgrading a nearly full database.
New 1 MiB ledgers use smaller SQLite pages. Existing ledgers keep their page size.
Increase the configured database limit before upgrading if the ledger has insufficient free space.

## What enters the queue

| Reason | Evidence available to Discovery |
| --- | --- |
| `experience` | A handled, retained operator turn, its subject, run and bounded excerpts. Reduction can also enqueue an unprocessed retained turn. |
| `observation` | A contradiction or late review for a retained originating experience. The original review and prediction remain independent. |
| `finding` | A newly saved foreground discovery, pinned by ID and revision. Forgetting or replacing the document invalidates that cue. |
| `interest` | A topic, motivation and optional questions. A background item can request one related follow-up. |

Settlement and learning writes record opportunities in their own SQLite transactions.
Orux groups up to four ordinary turns on one active subject before claiming the item.
Each turn keeps its own event and run IDs. Command runs remain separate.
A later event cannot join a page after admission.
Retiring a subject preserves retained evidence without reactivating its history.
A reused subject name cannot merge an archived episode into the new page.

The workflow gets one bounded working view for the item.
It can consult an originating receipt or a related turn by event ID through **Investigate**.
It can use **Recall** and **Consolidate** across authorised personal records.
**Reflect** receives the background evidence page. It cannot advance foreground reflection checkpoints.
Background session variables and admission attempts belong to the Discovery session.
Discovery has no command environment. Nested calls cannot acquire Shell, delegation, publication or approval rights.
The runtime supplies the same protected identity and duties to both layers.

The agent can save an interpretation with **Remember**, design a personal type with **Define** or update knowledge with **Encode**.
A revision conflict requires reconsideration against current evidence.
Reading a finding or finishing a queue item does not promote the finding.
An agent can leave it unconsolidated. The operator retains belief approval.

## Control attention and follow-ups

The foreground can request background work with this `interest` input.

```json
{"topic":"Drain protocol","motivation":"Check the next maintenance window","questions":["Which edition specifies the timeout?"]}
```

A successful request returns an item ID. It does not promise a conclusion.
Each origin can raise one primary interest. Each primary opportunity can request one related interest.
Orux rejects conflicting reuse. Follow-ups cannot recursively request more follow-ups.
An interest expires after seven days when the scheduler next considers it.
Expiry leaves source records and time-based obligations unchanged.

Discovery can call `signal` with a document ID, its read revision and a short `relevance` explanation.
The document must cite evidence. One item can raise one signal.
The same document revision cannot raise duplicate signals.
The next operator activation sees up to three current signals.
A handled reply acknowledges the presented signals. The agent chooses how to respond.
Signals never send messages or start an inference on their own.

## Diagnose interrupted work

![Review the item, execution and direct resource charges.](images/discovery-queue.png)

Orux admits one background item at a time when foreground work permits.
The default [budget](resources.md) allows 24 model requests per rolling hour.
Set the budget to zero to prevent further model requests.
Pausing stops new claims. Current executions can finish.
The queue holds 256 active or unresolved items. Check `overflow` for rejected opportunities.
A full queue leaves the original experience intact. Clear failed items before requesting more work.

Return ordinary text to finish. The result stays internal.
To defer, return `{"disposition":"deferred","reason":"Await the next edition","wake":"2030-01-01T10:00:00Z"}`.
Use a future UTC timestamp.
An item can make three automatic attempts. Delays start at 30 seconds and increase by 30 seconds per attempt.
A later requested wake takes precedence.
Orux checks durable learning receipts, follow-ups and signals before repeating work.
It leaves uncertain runs for investigation. Never retry an external action to repair learning.

Use [Discovery controls](discovery-ui.md) to examine each execution before retrying or discarding an item.
Discarding a blocked item allows later work to continue. It cannot undo an earlier write.
For an edited installation, retry installation only after resolving conflicting workflow names or incompatible contracts.
