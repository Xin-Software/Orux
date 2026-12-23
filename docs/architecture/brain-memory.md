[Engineering architecture](../architecture.md) · [Product direction](../../next-stage.md) · [Behavioural research](../brain-research.md)

# Memory and context for a persistent agent

**Target design for feature/brain.** See the [brain guide](../brain.md) for installed behaviour.
The examples describe design choices. They do not define configuration keys or API contracts.

An operator can interrupt a Relyx investigation to discuss Orux.
A delegated review can finish during that discussion.
The agent must answer “What about the second option?” from the discussion and deliver the review to its original destination.
After a restart or model change, it must resume the investigation without repeating confirmed work.

The [publication experiments](../brain-research.md) separated evidence delivery from the model's choice of action.
A model can retrieve a valid procedure and still choose to check the installation.
Measure continuity, useful evidence and outcomes. Leave the choice of method to the model.

## From stimulus to experience

```mermaid
flowchart TD
    A[Durable stimulus] --> B[Orient and resolve attention]
    G[(Memory graph)] --> B
    B --> C[Compose context]
    H[(Conversation)] --> C
    I[(Work and receipts)] --> C
    C --> D[Render provider request]
    D --> E[Reason and act]
    E -->|Tool exchange| C
    E --> F[Settle]
    F --> H
    F --> I
    F --> J[(Experience)]
    J --> K[Discovery queue]
    K --> L[Discovery and Explore]
    L --> G
    E <-->|Memory tools| G
```

Keep the editable **Orient → Reason and act → Settle** coordinator.
Orient checks identity, source, authority, references and due work. It prepares attention without a mandatory inference.
The Custom Agent chooses tools and their order. A routine reply needs no memory call or plan.
The runtime records effects as they occur. Settlement commits the outcome, delivery state and eligible learning opportunities consistently.
Recovery uses durable operation identifiers and receipts. Uncertain external effects still require reconciliation.

Discovery uses its own Custom Agent and context under the same identity.
It can defer opportunities, compare experiences, explore approved sources and revise personal knowledge.
It cannot inherit foreground command access, send replies, change grants or bypass publication and belief approvals.

## What survives an interruption

| Record | Owner and use |
| --- | --- |
| Identity | The operator defines role, personality, instructions and authority. Workflow revisions retain their pins. |
| Conversation | Orux preserves ordered exchanges for each authorised relationship. The user sees one continuous discussion across subjects. |
| Experience | Orux records eligible events, outcomes, effort and evidence references, even when the agent skips Attend. |
| Working state | The agent can keep task notes about constraints, findings, hypotheses, rejected approaches and open questions. |
| Operational state | Runs, receipts, commitments and external systems establish current facts. Refresh them before resuming work. |
| Graph | Nodes and relationships connect evidence to revisable understanding. |
| Attention | Each activation selects relevant information. Losing this selection must never lose work. |
| Rendered context | The provider receives an ordered projection. Orux can reconstruct it without a provider session or cache. |

Keep explicit conversation identifiers, recipients and reply routes for integrations and existing clients.
Never combine histories merely because two messages mention the same project.
Keep a user's recent turns available independently of background events and subject selection.
Preserve explicit exclusions from retention. Separate live delivery from permission to reuse an exchange.

Task notes are optional. Associate them with durable work identifiers and update them by revision.
Save useful checkpoints during work because an interruption can prevent a final model call.
Store concise findings and source references. Exclude private reasoning traces.
Completion releases working detail while outstanding promises and uncertainty remain independently discoverable.

## Associative memory in SQLite

Extend the existing store. Keep one authoritative record for each fact.
Use stable references for existing documents, procedures, observations, predictions, tasks and commitments.
Give concepts and entities their own records when no suitable source exists.

| Structure | Required information |
| --- | --- |
| Node | Stable ID, kind, scope, source and revision, label, concise description and salience |
| Edge | Endpoints, direction, relationship, scope, strength, confidence, validity and provenance |
| Evidence | Original incident and source identifiers, revision and supporting or conflicting observations |
| Attention | Selection scope, node, activation and last meaningful use. Rebuild this information when necessary. |

Index both directions of traversal. Commit local links with their source revisions where possible.
Use durable, replayable jobs for derived summaries and embeddings. Ignore stale results and retain lexical search during outages.
Expose indexed search and traversal behind a small storage interface. Avoid a second writable knowledge store.

For example, a decision **applies to** an installation and **derives from** two independent executions.
A later decision can **supersede** it for that installation alone.
Keep the original evidence and distinguish observed outcomes from inferred causes.
Replaying a receipt or summarising an incident twice adds no independent support.

Check visibility before ranking, traversal, expansion and rendering.
An inaccessible node must reveal no label, count, path or cue.
Apply source restrictions to derived content. Recheck access after revocation and invalidate affected projections.
Treat recalled material as evidence. Only runtime policy can grant authority.

### Attention and tools

Seed attention from explicit references, recent dialogue, live obligations, previous focus and lexical or semantic matches.
Allow several subjects to contribute. Propagate relevance through applicable edges with diminishing weight.
Normalise highly connected nodes and stop cycles. Prefer current evidence and surface material contradictions.
A familiar project name alone should rarely bring an entire project into context.

Activation measures present relevance. Strength describes an association. Salience describes significance.
Confidence measures evidential support. Repeated retrieval alone cannot increase confidence.
Let activation fade with elapsed time and intervening activity. Fresh evidence can reactivate old associations without restoring a retired session.

Provide small optional cues containing titles and references. Compare them with tool-only access.
Expose search, inspection, traversal, deliberate retention, association, revision and withdrawal through existing capabilities where practical.
Return concise results with provenance and expansion references. Withdrawal from recall and deletion have separate semantics.
Preserve agent-defined document schemas and existing approval rules.

### Discovery and learning

Offer eligible conversations, outcomes, corrections and unexpected results to Discovery.
Keep evidence available even when an opportunity remains dormant.
Consider role relevance, recurrence, surprise, consequence, likely future benefit and investigation effort.
New independent evidence can justify revisiting an earlier decision to defer.

Use comparable historical outcomes for routine expectations. Reserve Predict for deliberate forecasts before an effect.
Show relevant outstanding predictions to the foreground. Preserve the original intent even if the agent changes approach.
Discovery compares predictions with actual observations, including late evidence. Missing evidence preserves uncertainty.
Keep the desired outcome separate from the expected outcome.

## Continuous context management

Distinguish available records, the logical selection and the exact rendered messages.
Reassess relevance before inference. Preserve the existing rendering while it remains correct and useful.
The editable context workflow manages sections independently. The runtime enforces authority, request fit and valid tool exchanges.

| Section | Example share | Maintenance |
| --- | ---: | --- |
| Identity and required tools | Actual size | Keep stable until configuration or permissions change. |
| Conversation | 20% | Protect recent dialogue and compact complete older blocks independently. |
| Retrieved memory | 15% | Release recoverable detail and retain useful references. |
| Working state | 20% | Preserve constraints, decisions, uncertainty and resumption points. |
| Execution | 45% | Keep recent complete exchanges. Reduce resolved diagnostics to outcomes and receipts. |

Allow a per-model preference in tokens or as a percentage of the model window.
A workflow can override the preference within operator policy.
For a million-token model, trial 25% or 250,000 input tokens. These figures are experimental.
Reserve required output space and respect provider input limits. Deduct fixed instructions and tools before distributing the preferred input allocation.
Apply the shares to the remainder. Allow borrowing and reclaim conversation space when needed. Never pad a section.

Maintain context below the preference as information becomes obsolete.
Pressure increases above the preference. Crossing it alone neither ends reasoning nor rejects work.
Protect current instructions, request, unresolved effects and complete tool exchanges.
If essential input cannot fit, surface the constraint and preserve resumable state. Never silently truncate an instruction.

### Conversation blocks

Keep recent exchanges verbatim. Close older blocks at suitable discussion boundaries.
Use immutable source ranges and preserve message roles, corrections, decisions, unanswered questions and references.
Consolidate older summaries less frequently. Regenerate from retained originals when necessary to limit drift.
A subject switch alone requires no rewrite.

Give summarisation and Discovery independent checkpoints over the same source range.
Publish a replacement only if its source revision remains valid. Preserve later appends.
A failed summary leaves the previous representation usable. Failed learning must never block conversation.
Apply retention and deletion policy to originals, summaries, derived links and pending work.

### Cache-aware rendering

Cache reuse depends on the ordered prefix. A change near the start can invalidate every later boundary.
Logical sections can share a physical message sequence. Append retrieved evidence where the tool returned it.
Keep message roles, tool ordering, schemas and content boundaries stable.
Keep changing timestamps, resource counters and operational snapshots outside stable instructions.

| Candidate prefix endpoint | Likely reuse |
| --- | --- |
| Identity and stable capabilities | Across compatible activations |
| Historical conversation blocks | Until consolidation or a correction |
| Recent conversation | Across calls within the same discussion |
| Rolling execution | Across successive tool calls |

These endpoints are candidates. The provider adapter selects eligible boundaries and supported lifetimes.
Use implicit caching as a baseline. Test explicit boundaries on stable prefixes with a rolling implicit endpoint.
Compare short retention with extended retention using observed gaps and write charges.
Preserve normal execution when a provider lacks cache controls.
Consult the [provider guide](https://developers.openai.com/api/docs/guides/prompt-caching) and [pricing](https://developers.openai.com/api/docs/pricing) for each model.

Avoid rewriting a reusable prefix solely to remove harmless redundancy.
Reconsider rendering after completion, interruption, likely expiry, model change or increasing pressure.
Correct stale or misleading material immediately. Rebuild after scope changes and never rely on cache keys for isolation.
Keep caching decisions outside the model's instructions.

Measure total input, cached reads, writes by lifetime, ordinary input, output, latency and price version.
Use disjoint billing categories and apply the applicable request tier. Report unknown usage separately from zero.
Compare total cost per completed task, including summarisation and Discovery.
Record the first changed section and potential prefix reuse separately from provider-confirmed reads.
Use scoped fingerprints and counts in diagnostics. Exclude prompt contents and credentials.

## Compatibility and evidence of success

The current [brain](../brain.md#continue-a-discussion) supplies recent dialogue independently of explicit subject selection.
[Discovery](../discovery.md) processes queued opportunities. [Resource records](../resources.md#compare-model-input-and-cache-usage) include reported cache usage.
The supplied manager supports [section preferences](../brain.md#set-a-preferred-input-size).
It projects the existing messages at request admission. It preserves the checkpoint until a separate capacity limit applies.
[Recall](../brain.md#interpret-and-correct-memory-links) now traverses indexed dialogue and document relationships on demand.
The SQLite projection uses existing source rows as nodes. It builds the initial links in one transaction.
Existing document links bind to the revisions available at migration. Earlier target revisions cannot be reconstructed.
New links bind when the source revision is saved. The graph checks both revisions at lookup.
[Discovery](../discovery.md#review-memory-relationships) can assess and edit exchange links through Relate.
It compares eligible recent and linked excerpts at the originating turn. It checks access again before writing.
Each Discovery receipt has a pair revision. Its optional assessment records evidence IDs, confidence and the basis for the decision.
The operator can page through past reviews. Discovery receives up to three per visible pair, including withdrawals.
A missing citation suppresses the assessment. Review history stays out of the foreground prompt.
An edit and its receipt commit together. Later opportunities can revise a tentative relationship.
An operator edit or withdrawal protects that pair. Repeated confirmation does not increase evidential support.
The exchange index advances with settlement. Startup also processes exchanges from older versions.
Recall resolves references to active subjects, tasks, promises and follow-up work from existing records.
These references identify sources. Only exchanges and documents support neighbour expansion.
Each lookup considers up to eight neighbours per node and follows correction chains to a bounded depth.
Document traversal visits at most 24 records. The existing evidence limits still apply.
Independent concept nodes, activation scores, hierarchical summaries and explicit cache controls remain design proposals.
Existing subject IDs, pins, retained episodes and follow-up links must remain resolvable.
Map them to source references without inventing missing history.
Keep old workflow revisions, grants and sessions usable. Adoption requires operator review.
Rollback must preserve new evidence and prevent duplicate effects.

Evaluate a developer workload across interruptions, concurrent work, changed facts and a model replacement.

| Scenario | Observable result |
| --- | --- |
| The model skips Attend and the user refers to “the second option”. | The next request includes the original options in order. |
| A review finishes while the user discusses another project. | The review reaches its original destination. The discussion keeps its focus. |
| A block closes during a correction and restart. | Every allowed turn remains recoverable. Discovery counts each incident once. |
| Two installations require different settings. | Retrieval preserves scope, contradictory evidence and the current revision for each installation. |
| A user loses access after retrieval. | Subsequent inputs and tools exclude restricted content and derived cues. |
| Hundreds of commands precede a follow-up. | The agent can recover the objective and decision without replaying every command. |
| A different provider resumes the task with an empty cache. | The agent checks current state and avoids repeating confirmed effects. |
| A context policy reduces cost. | Compare continuity, outcomes and latency against the same workload before adopting it. |

Tune cue size, activation weights, section shares and cache lifetimes from evidence.
Keep operator ceilings independent of these preferences. Preserve model discretion over how to solve the task.
