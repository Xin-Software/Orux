# Unified memory experiment

This opt-in path covers local operator work and Discovery windows. Use an isolated installation.
The default brain, public operator notes and general document contracts remain available.
Switching profiles does not migrate existing material.

## Activation

Set ORUX_EXPERIMENT_INDEX to unified. Set ORUX_EXPERIMENT_WINDOW_TURNS to 8 and ORUX_EXPERIMENT_EXPERIENCE_BYTES to 4096.
Keep both history and recall enabled. The benchmark selects combined memory.
Install automatic Discovery to maintain the graph. Without Discovery the same installation records and searches settled exchanges.
Use a fresh database for each policy. Existing conversations do not get a retrospective import.

## Read and write paths

The runtime captures eligible exchanges at settlement. Each exchange receives a stable address such as m17.
This ensures that the address exists before context pressure displaces the turn.
The immediate context retains whole recent exchanges. The compacted section lists up to eight recent displaced addresses.
The foreground index shows up to three relevant starters. Full-text search returns up to four full memories.
Use recall with search:keywords or open:ID. A link carries the destination title, description and the author's relationship explanation.
The reader can follow links explicitly. A visited set prevents duplicate destinations within a result.

Encode accepts a payload with title, description and content. Each optional link contains id and description.
Supply source memory IDs outside the payload. To revise a summary, open it first and provide id and expectedRevision.
A revision replaces the body, including its outgoing links. A stable address follows its target across revisions.
The runtime keeps the contributing sequence IDs for access checks. Those IDs are separate from navigable links.
A source exclusion can hide every dependent node. Model-selected sources cannot prove factual entailment.

## Retention and recovery

Discovery can pass replace inside the payload. Each entry names a memory to retire into the saved node.
The transaction checks current reads, source eligibility, age, protection, active references and commitments.
Foreground-created entries carry protection. The store also checks explicit operator retention on contributing exchanges.
An unresolved promise conservatively blocks retirement across the installation.
Automatic source nodes require a merge to change their representation.
A merge redirects old addresses. Readers follow the redirect chain through a recursive query.
The graph updates its search index, revisions and operation receipt within the existing command transaction.

A memory must remain unchanged for seven days before retirement.
Collection requires 30 days since creation and 23 days since retirement.
Local settlement checks up to 64 retired records. Collection removes eligible graph bodies and retains the alias and timestamps.
A retired body remains in graph_versions during the recovery interval. The experiment has no operator rollback interface.
Operational records and external archives have independent lifetimes. Graph expiry cannot guarantee erasure of their contents.
The trial ages only disposable source nodes. The smoke test also advances retirement timestamps to exercise actual collection.

## Consolidation review

Compared with e1df94fa, the experiment adds 756 production lines and removes 15.
It adds five opt-in SQLite tables, including the search index. The visibility view is temporary.
The counts below measure the existing files that contain overlapping responsibilities.
Some files also serve independent contracts. Their full sizes overstate possible savings.

| Existing responsibility | Files | Lines | Disposition |
|---|---:|---:|---|
| MemoryDirectory and MemoryReference | 2 | 148 | Replace experimental address presentation after compatibility tests. |
| ExchangeTraversal, DialogueIndex and RelationshipHistory | 3 | 242 | Keep historical conversation semantics until equivalent access checks pass. |
| PersonalLearning, LearningChanges and LearningTypes | 3 | 341 | Separate generic memories from executable procedures and general documents. |
| BeliefRevisionReader and ConsolidateCommand | 2 | 107 | Verify consumers before removing queued belief updates. |
| ExperienceQuery, ExperienceWindows, ExperiencePolicy and RecallRecords | 4 | 712 | Consolidate selection and navigation while retaining immediate history and permissions. |

The 14 files comprise 1,550 lines at the comparison commit. The experiment cannot justify deleting all of them.
Do not remove prediction settlement, commitment delivery, operator edit protection, public document operations or execution recovery.
The graph still needs a policy for superseded revisions of active nodes and an operator-facing recovery path.
The independent retained-run admission limit also needs assessment before long-duration deployment.
