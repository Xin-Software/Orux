# Compaction by reference

This experiment runs at the Host inference boundary. It leaves the installed Orux coordinator and native Discovery scheduler unchanged.
Use a private database per installation and security principal. Do not expose this archive across grants.
The caller owns the database path, retention policy and model transport.
Only synthetic benchmark data belongs in the test database.

## Transcript and context

The adapter commits each completed turn to SQLite. A turn preserves the operator request, tool arguments and results, reply and status.
Raw receipts remain in the original row. Model views represent earlier memory lookups by result IDs to avoid recursive copies.
The adapter retains complete exchanges across changes of topic while space permits.
The test runner closes the previous thread when it moves to another conversation.

The history budget defaults to 4,096 serialized bytes for stress testing.
It excludes the current question, memory index, declarations and new tool results.
This is a history allowance, separate from the provider request limit.
When history overflows, the archive groups old turns until the recent suffix uses at most 65% of the allowance.
Groups contain at most four turns. Large exchanges, tool boundaries and changes in vocabulary influence segment selection.
The grouping uses text overlap. It does not infer an authoritative subject or task completion.

Each episode receives a stable ID. The transaction attaches original turns to that ID.
The archive merges adjacent groups into collections until at most two root references remain.
Parent summaries never replace the source rows.
The model sees available root summaries and an index of up to four matching records outside the immediate view.
A reference that exceeds the remaining history allowance stays searchable.

Use `search_memory` for keyword lookup, `read_memory` for a record and its links, and `restore_memory` for evidence.
Start with `after=0`. Use the returned `nextAfter` cursor for subsequent pages of four exchanges.
A turn lookup can return the original evidence directly. A collection lookup shows child links.
Knowledge points back to the supporting episode. Reading the episode also exposes the knowledge link.

## Scheduling

| Arm | Policy |
|---|---|
| extract | Build short excerpts without extra inference. |
| foreground | Replace excerpts with model summaries before returning the view. |
| background | Return excerpts immediately. A worker summarises episodes and collections asynchronously. |
| discovery | Use background summaries and schedule a separate knowledge extraction task for each leaf episode. |

Discovery examines the original exchanges from each compacted episode.
It can decline to create knowledge. It cannot call tools or edit the transcript.
The worker records a knowledge item as evidence with a source link. It does not validate the item's truth.
The current experiment does not reconcile contradictory knowledge across episodes.

Set `--discovery-seconds` on the discovery arm. The benchmark uses one second.
Zero disables knowledge extraction. The worker checks due work after its summary batch.
This is a minimum interval between checks. It does not guarantee completion by a deadline.
One worker per archive processes queued records. It never holds the write transaction across inference.
Shutdown waits for an in-flight batch. Unprocessed jobs survive reopening the same database.
A worker exception stops retries until restart. The report gives errors and pending jobs.
The benchmark removes its disposable database after recording final metrics.
The standalone worker does not inherit native weekly budgeting or permission checks.

## Verification

Run `python experiments/context/test_episodes.py` for local policy checks.
The branch workflow prepares a dedicated Host account before injecting the benchmark key.
The live jobs require the explicit commit prefix `[host-episodes]` and a change to the workflow or experimental code.
Run `python tests/benchmarks/episode_report.py benchmarks/episodes/2026-12-31-host/*.jsonl` to validate the recorded trials.

## Time-window consolidation

The separate experiment in windows.py implements a second policy. Use it with deterministic compaction and per-episode knowledge extraction disabled.
Attach Windows before the first turn. It timestamps new exchanges in the same SQLite transaction.
The worker groups up to eight unconsumed episodes by the observation time of their earliest turn.
A window starts at the oldest available observation. The configured span bounds its width.
The polling interval controls how often the process checks for available episodes. Zero disables polling.
The worker can process a partial window on each tick. It never reads uncompacted turns.
The window runner uses a one-second interval and a 3,600-second maximum span.

Each pass can add a new key, revise an existing key or leave it unchanged.
The consumer commits the updates and consumption markers in one transaction.
Each revision cites original episode IDs. Look up a revision with history and follow its sources with restore.
Current returns only the latest revision per key. The model decides whether two observations describe the same fact.
The example supplies the small current knowledge set in full. It does not implement large-scale indexing or semantic conflict resolution.
Avoid multiple consumers on a shared database.

Run `python experiments/context/test_windows.py` for the time and revision checks.
Use the dedicated window-host workflow to reproduce the live follow-up with the prefix `[host-windows]`.
