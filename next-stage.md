# Orux as a persistent autonomous agent

**Design direction.** One Orux instance represents exactly one autonomous agent.
The agent has one identity, one set of responsibilities and one operator-defined limit on its authority.
It can maintain many conversations and coordinate many concurrent tasks.

This document records the product direction and its constraints.
It distinguishes current behaviour from proposed behaviour.
Examples illustrate the design. They do not define a released API or configuration format.

## The product experience

Our original goal was a lightweight alternative to Hermes with stronger built-in workflow tooling.
The [current introduction](README.md) starts with a browser workspace for building and running workflows.
The new experience starts with an agent that can accept responsibility for work.

An operator installs Orux, configures identity, model access and permissions, then starts a conversation.
The operator can ask what needs attention without selecting a workflow or remembering a session identifier.
The agent can answer, act, ask for clarification or arrange follow-up work.

The workflow designer remains central to the product.
Operators can inspect decisions, test alternative behaviour and define repeatable procedures.
The agent can use the same facilities to improve its own work.

A dedicated Raspberry Pi remains a target deployment.
An idle agent should make no inference requests.
It should retain enough durable state to recover without keeping every conversation or development environment active.
Measure idle memory, active memory and inference usage separately.

## One identity, many executions

| Concept | Responsibility |
|---|---|
| Instance | The instance represents the agent across restarts, sessions and workflow revisions. |
| Brain | One designated workflow coordinates the agent's work. |
| Runtime | Orux supplies persistent state, scheduling, execution, recovery and policy enforcement. |
| Workflow | A reusable definition describes how to perform a task. |
| Session | A session preserves workflow state for related executions. |
| Working context | A bounded record preserves attention to an objective across activations. |
| Execution | One execution runs a particular workflow revision with specific input and authority. |
| Environment | An environment determines where commands run and which resources they can access. |
| Skill | A skill explains how to use an existing capability. It grants no authority. |

A model activity inside another workflow can reason about a task without becoming another organisational identity.
Running an independent agent with different responsibilities requires another instance.

```mermaid
flowchart TD
    Messages[Conversations and external events] --> Inbox
    Timers[Due commitments] --> Inbox
    subgraph Orux
        Inbox[Durable inbox] --> Brain[Editable brain workflow]
        Brain <--> Memory[Identity, memory and commitments]
        Brain <--> Sessions[Task and conversation sessions]
        Brain --> Engine[Workflow engine]
        Engine --> Tools[Tools and environments]
        Engine --> Events[Results and requests for input]
        Events --> Inbox
        Brain --> Shell[Bash]
        Shell --> API[CLI and JSON-RPC]
        API --> Engine
    end
    Events -. Optional external routing .-> Beax
    Beax -. Selected events .-> Inbox
```

The diagram shows two possible delivery paths for workflow events.
Use one logical delivery per event and recipient. Preserve event identifiers across routing retries.

## The brain is an ordinary workflow with a special role

Orux supplies a working default brain. Operators can inspect, edit, validate, test and publish it through the normal designer.
The default can use a Managed Agent. An operator can replace its reasoning loop without replacing the runtime.

The runtime supplies the brain's operating context.
This includes identity, instructions, pending events, memory access, time, available capabilities and current authority.
The Shell environment controls command execution separately.
A brain can run with host access, sandbox access or no Shell grant.

The brain decides what matters, which context to retrieve and which work to delegate.
Clear instructions guide its judgement about priority, ambiguity, escalation and communication.
The runtime enforces permissions, budgets and execution rules regardless of those instructions.

### Activation and recovery

A stimulus starts a short execution of the designated workflow.
Typical stimuli include a message, an integration event, a due reminder or a delegated request for input.

1. Orux records the stimulus and its origin before acknowledging delivery.
2. The brain retrieves relevant commitments, conversations and current task state.
3. It decides whether to respond, delegate, update existing work, defer or ignore the stimulus.
4. It records decisions, references to outstanding work and any promised follow-up.
5. Orux records the disposition and makes the next stimulus eligible for processing.

A deferred item needs a reason and a condition for reconsideration.
A scheduled wake-up should have a purpose. An empty inbox requires no model loop.

Preserve the source, event identifier, conversation reference, resource reference and reply destination when available.
Keep authenticated sender information separate from claims inside message text.
A message can request an action. Its contents cannot grant permission.

Retries must preserve logical request identifiers.
After a crash, reconcile outstanding effects before repeating a push, notification, deployment or delegation.
An uncertain result requires investigation. A missing response alone does not establish failure.

### Guardrails

The designated revision must accept the runtime's stimulus contract and return a valid disposition.
The exact schemas remain open.
Validation must reject incompatible revisions before activation.

The operator controls the active brain, protected identity instructions, credentials, budgets and maximum permissions.
The brain can propose changes to itself and test drafts within its grants.
The proposed default requires operator approval before activating a brain revision.

Keep a recoverable default and the last working revision.
Provide an administrative recovery path that works when the brain cannot run.
Prevent repeated failures from creating an unlimited cycle of notifications and retries.

## Memory and attention

Each brain activation reconstructs the information it needs from durable records.
The agent can resume work after a restart or brain revision without a permanent coordination transcript.
Orux currently scopes [Managed Agent history](docs/capacity.md) to a session, workflow revision and activity.
The proposed working contexts have independent identities and lifetimes.

### What survives a change of focus

| Information | Authority and lifetime |
|---|---|
| Identity, duties and limits | Operator instructions and runtime policy govern every activation. |
| External facts | Refresh issues, branches, discussions and development environments at their source before consequential decisions. |
| Execution facts | Inspect Orux runs, receipts and pending interactions. Reconcile these records after restart. |
| Working memory | A bounded set of contexts preserves objectives, recent episodes and resumption cues. |
| Episodic memory | An experience records what happened, when, under which conditions and with what evidence. |
| Semantic memory | Revisable knowledge records beliefs, preferences, lessons and their supporting or conflicting evidence. |
| Intentions | A promise survives until fulfilment, cancellation or an explicit decision to release it. |
| Expectations | A prediction survives until evaluation, withdrawal or expiry with an unknown outcome. |
| Procedural memory | Skills explain techniques. Versioned workflows perform repeatable operations. |

Answer “What am I working on?” from current executions, external assignments, pending interactions and open intentions.
Keep stable references between these records. Avoid a second task tracker.
A completed execution can still leave a promise outstanding.

### Default brain workflow

The runtime supplies durable delivery, transactions, timers, resource limits and authority checks.
Editable workflows decide what deserves attention, what to retrieve, what to remember and when to forget.
The names below describe responsibilities. They do not require separate services or a model call for every step.

```mermaid
flowchart TD
    A[Durable stimulus] --> B[Match references and due records]
    B --> C{Direct attention}
    C -->|Ignore or defer| D[Record disposition and any wake condition]
    C -->|Attend| E[Select or reconstruct a context]
    E --> F[Recall evidence and assemble input]
    F --> G[Reason and decide]
    G -->|Respond or plan| H[Record decisions and intentions]
    G -->|Act or delegate| I[Record predictions and request the action]
    I --> J[Observe result or receipt]
    J --> H
    H --> K[Update resumption cues and queue reflection if needed]
    K --> D
    L[Later result or due check] --> A
```

1. **Orient.** Match event, execution, resource and conversation identifiers against records visible to the caller.
   Retrieve due items and a short list of candidate contexts.
2. **Direct attention.** Handle unambiguous matches deterministically where appropriate.
   Use judgement for ambiguous requests, competing priorities and unrelated interruptions.
   Ask for clarification when an incorrect association could affect the outcome.
3. **Select and recall.** Continue, resume or create a context. Consult another context without merging its history.
   Retrieve relevant knowledge, experiences, skills and commitments within the inference budget.
4. **Decide.** Give the reasoning activity the protected instructions, current stimulus, objective, selected history and evidence.
   Allow bounded investigation. Delegate work that would occupy the coordinator for an extended period.
5. **Observe.** Evaluate immediate outcomes against prior expectations. Reconsider the plan when an observation invalidates an assumption.
   An admission receipt establishes acceptance only. Later outcomes return through the inbox.
6. **Conclude.** Persist decisions, outstanding effects, promises, resumption cues and required follow-up before marking the stimulus handled.
   Reuse logical identifiers during recovery. Stop when no eligible stimulus remains.

The default catalogue includes attention, recall, context management, compaction, reflection, consolidation and review workflows.
Operators can change their models, budgets and procedures independently within runtime limits.
Review wakes for specific obligations, deadlines or unresolved effects. Idle time alone never triggers inference.

### Routing and resumption

A working context represents temporary attention to an objective.
A session owns workflow state and follows existing execution ownership rules.
A conversation identifies a communication thread. An episode groups related observations within a context.
These relationships can overlap. Selecting a context neither acquires a session nor grants access to its resources.

The developer deployment normally keeps one task session per issue or feature.
A discussion with Products and a technical investigation can use separate contexts concerning the same session.
An issue, branch, pull request and Chat thread can identify related work.
Preserve the incoming reply destination even when consulting another context.

Update resumption cues at meaningful decisions. A sudden interruption may prevent a final model call.
An illustrative record follows.

```yaml
context: recovery-investigation
objective: Verify recovery after sandbox expiry.
references:
  - github:Xin-Software/Relyx#42
  - github:Xin-Software/Relyx#48
  - session:relyx-42
  - execution:verification-123
last_observation: The remote branch contained the checkpoint before expiry.
next_action: Compare the recovered commit with the verified checkpoint.
unresolved:
  - Did any local changes follow that checkpoint?
```

Before resuming, check current execution and repository facts. Treat the last observation as historical evidence.

### Bounded contexts and progressive fading

The focus of attention contains the input selected for one inference.
Other contexts remain on disk. Switching focus alone requires no compaction.
Apply configurable limits to the number of working contexts and their aggregate retained detail.
Enforce the existing per-request capacity limits independently.

| Representation | What remains available |
|---|---|
| Detailed | Recent complete turns, observations and relevant tool results support direct continuation. |
| Reduced | Episode summaries replace older turns. Current work retains detail. |
| Condensed | Decisions, unresolved questions, significant evidence and the next action support resumption. |
| Retired | Remove the context from selection and capacity accounting. Future work reconstructs a new context. |

Estimate accessibility on demand from elapsed time, intervening activity, frequency and spacing of use, relevance and objective completion.
Repeated meaningful use across weeks should outweigh a burst of incidental lookups.
A quiet weekend should cause less fading than hundreds of unrelated decisions.
Nearby deadlines can raise priority. A distant promise need not keep a context alive.
Recall frequency affects accessibility. Only new evidence can increase factual confidence.

Under pressure, reduce detail in less useful contexts first.
Protect the current turn, required tool call and result pairs, and unresolved effects.
Before admitting another context, free sufficient capacity or defer admission with a retry condition.
Never silently discard unprocessed evidence to satisfy a limit.

Treat a decision, hypothesis rejection, investigation outcome or change of objective as a possible episode boundary.
Preserve significant details even when the surrounding episode has low relevance.
A context can regain priority after partial compaction. Retrieve original evidence when the summary lacks necessary detail.

### Reflection, compaction and retirement

1. Select a stable range of complete turns. Record its context revision and source identifiers.
2. Reflect on previously unprocessed observations before removing detail. Compare candidates with existing memories.
   Preserve useful corrections, surprises and decisions. A routine episode can produce no new memory.
3. Produce a continuity summary for the next representation. Link conclusions to original observations and preserve uncertainty.
4. Commit memory changes, the reflection checkpoint and the replacement representation consistently.
   If work fails, retain the previous representation. Reject stale replacements when another activation changes the context.
5. Retire the context when its remaining detail no longer justifies a slot.
   Verify that outstanding promises, predictions, interactions and execution references remain independently discoverable.

Use stable source references to prevent repeated reflection from counting the same observation as independent evidence.
A previous summary can supply background. Repeated summaries cannot establish additional support.
Transcript retention and deletion follow separate policy. Retirement must work even when the original transcript later expires.
A renewed request uses surviving memories, resumption evidence where available and fresh operational facts.

## Expectations, intentions and learning

An intention records what the agent undertakes to do. An expectation records what it predicts will happen.
Both can wake the brain independently of a working context.

| Record | Example | What causes reconsideration |
|---|---|---|
| Intention | Report verification results to Products in the original thread. | Verification finishes or a review date arrives. |
| Expectation | Verification will finish within 15 minutes with high confidence. | A result arrives or the deadline passes. |

Store the objective, evidence references, trigger, review time and lifecycle state needed for each obligation.
Preserve the recipient and reply destination for communication commitments.
Match exact event identifiers and timers without inference. Use semantic cues to recall relevant promises during other conversations.
Deduplicate concurrent triggers. Disable satisfied cues after confirming the intended effect.

For consequential actions, record the prediction, confidence, scope and evaluation criteria before requesting the effect.
Link the prediction to the logical action. A workflow can supply deterministic criteria without another inference call.
Record observations and subsequent evaluations separately. Preserve the original prediction when revising an estimate.

A missed deadline establishes lateness only when the evidence supports it.
Check the current execution and external state. Missing evidence can leave the outcome unknown.
Avoid treating unresolved predictions as failures when evaluating the agent's historical judgement.

### Salience and consolidation

Assess surprise against the prior prediction. Assess consequence independently.
An unexpected success can disprove a presumed prerequisite. An expected loss of work can still demand immediate action.
Consider novelty, relevance and evidence quality alongside surprise and consequence.

| Situation | Default response |
|---|---|
| Routine confirmation | Continue with minimal bookkeeping. |
| Useful observation | Preserve the source for reflection at an episode boundary or compaction. |
| Observation invalidates the current plan | Reconsider before further dependent actions. Reflect immediately when necessary. |

Local reflection extracts experiences from a specific episode.
Consolidation compares distinct experiences across contexts when sufficient new evidence accumulates.
It can revise knowledge, identify systematic estimation errors or propose changes to skills, workflows and document definitions.
Preserve contrary evidence and superseded conclusions. A later fix can invalidate a lesson while the original incident remains accurate.
Apply existing publication and approval rules to learned procedures.

## Document storage and recall

Use the existing Orux SQLite store for authoritative agent records.
Keep Elsa's execution persistence under its existing ownership.
Use JSON documents for cohesive records and indexed fields for operations that need deterministic lookup.
Keep messages and other unbounded sequences separate from their parent documents.
Do not maintain a second writable Markdown tree. Explicit imports and exports can support portability.

| Logical collection | Contents |
|---|---|
| Working contexts | Objective, resumption cues, episode references, activation history and compaction checkpoints. |
| Messages and episodes | Ordered turns, observations, source ranges and summaries. |
| Memories | Experiences, beliefs, preferences, lessons and knowledge about the agent's own performance. |
| Intentions and expectations | Durable triggers, predictions, commitments, observations and evaluations. |
| Document definitions | Versioned JSON Schemas and permitted retrieval settings for specialised records. |

These collections describe logical ownership. They do not prescribe a table per concept.
Use the same document capability through authorised workflows and clients.
Keep unrelated application documents outside automatic personal recall unless policy includes them.

### Agent-defined structures

Orux owns document identity, type, schema version, revision, provenance, timestamps and access controls.
Keep recall counters separate from content revisions. Validate agent-defined payloads against their pinned schema.
Protect runtime contracts for delivery, scheduling, authority, execution and recovery.

An agent can start with generic experiences.
When consolidation identifies a recurring pattern, the agent can define a specialised type and validate representative examples.
The following example describes a possible definition.

```json
{
  "name": "compatibility_issue",
  "version": 1,
  "schema": {
    "type": "object",
    "properties": {
      "technology": { "type": "string" },
      "platform": { "type": "string" },
      "symptoms": { "type": "array", "items": { "type": "string" } },
      "resolution": { "type": "string" }
    },
    "required": ["technology", "symptoms"]
  },
  "index": {
    "exact": ["technology", "platform"],
    "semantic": ["symptoms", "resolution"]
  }
}
```

Provide searchable defaults. Validate optional index requests against the schema, permissions and resource limits.
A new definition version leaves prior documents readable. Require explicit migration before changing their interpretation.
Check expected revisions on edits. Preserve source references across revisions and record typed links such as supports, contradicts or supersedes.

### Consistency and search

Commit document changes, revision history, link updates, full-text changes and any embedding jobs in one SQLite transaction.
Use SQLite FTS5 for lexical retrieval. Verify availability in the packaged runtime.
Generate optional embeddings outside the write transaction.
Publish and retrieve vectors only for matching document IDs, revisions, content hashes and embedding models.
Reject late results after edits or deletion. Retry failed jobs within limits.
Keep exact and lexical retrieval available during outages. Expose incomplete semantic coverage to callers.

Combine exact references, lexical results, optional vector similarity and bounded relationship traversal.
Apply access checks before returning content, following links or sending text to an embedding provider.
Deduplicate evidence and fit selected results within the inference budget.
Treat recalled text as evidence. It cannot change protected instructions or confer authority.

### Example across a context lifetime

1. Products requests a recovery check. The brain links the discussion to Relyx issue 42.
2. It records an expected duration and a promise to report the result, then delegates verification.
3. Another discussion takes focus. Verification continues in its own session.
4. The deadline passes. The brain checks the execution and finds it waiting for input.
5. The agent resolves the authorised question. Unrelated work eventually displaces the recovery context.
6. Reflection preserves the verified checkpoint and the remaining uncertainty. The brain retires the context.
7. A completion event matches the durable obligation. The brain reconstructs the investigation and verifies the recovered commit.
8. It reports the result to the original thread and closes the promise after confirming delivery.

## Concurrency and supervision

Use one primary coordination session by default. Each activation selects its own working context.
Serial brain decisions reduce conflicting instructions and duplicate commitments.
Independent tasks can continue while the brain handles another message.

Today, [session ownership](docs/environments.md#sharing-state) normally permits one active execution tree per session.
Other submissions queue. A quiet wait for human input can release ownership.
A [workflow call](docs/workflow-invocation.md) releases its worker slot while waiting for its child.
An active child can still keep the calling session occupied.

### Call workflow and Delegate workflow

Add **Delegate workflow** as a separate activity.
The canvas should show whether the next activity needs a result or only a receipt.

| Behaviour | Call workflow | Delegate workflow |
|---|---|---|
| Continuation | The caller waits for a child outcome. | The caller continues after admission or rejection. |
| Output | The child supplies its declared result. | Orux supplies an execution reference on acceptance. |
| Session | Existing call rules apply. | The target uses a new or existing independent session. |
| Lifetime | The call participates in the caller's execution tree. | Accepted work survives the caller's completion. |
| Cancellation | Existing propagation rules apply. | Cancelling the caller alone leaves accepted work running. |
| Later failure | The caller handles the failure through its graph. | Orux records the failure and signals the responsible recipient. |

Reuse workflow selection, revision pinning, typed input validation, grants and session selection.
Allow workflow authors to select call or delegation when assigning a callable to a model activity.
Preserve existing call behaviour and existing assignments.

A delegation can create a unique session or select a stable named session.
The caller explicitly supplies input. The target keeps its own variables and conversation history.
The caller can request no environment, an authorised environment or explicit inheritance.
Reject conflicting settings for an existing session.

Record the initiating execution, session, target revision, resulting execution and correlation identifier.
Retain a stable receipt for retries. Acceptance means Orux has recorded responsibility for running the work.
The receipt makes no claim about eventual success.

### A discussion arrives during implementation

1. The brain delegates issue 42 to its task session and records the receipt.
2. The brain returns to idle while implementation continues.
3. A discussion update arrives for issue 31.
4. The brain retrieves issue 31, responds and records the decision.
5. Implementation requests clarification about issue 42.
6. The brain consults the relevant discussion and answers the pending interaction when authorised.
7. Completion prompts the brain to inspect results and arrange verification.

A second event can still wait behind a current brain decision.
Keep brain executions short. Avoid holding the primary session while polling a long-running operation.
A new request for a busy task must respect that session's existing ownership.

### Authority and interruption

Session relationships organise context. Execution lineage records causality. Grants determine supervisory authority.
A reporting workflow can share the developer session without receiving cancellation rights.
The brain can supervise authorised work that a schedule or another workflow started.

Support discovery, inspection, cancellation and responses to pending interactions through the common API.
Preserve human-only approval gates. A request for input may require an operator decision.

Cancellation requests do not prove termination.
Track local execution and external work separately until both reach known outcomes.
Report uncertain effects before retrying or assigning replacement work.

Pause, resume and unsolicited instructions remain separate design questions.
A safe pause needs cooperation from the running activity and a recoverable checkpoint.
Do not promise interruption at an arbitrary Shell instruction.

### Events and integration

Expose completion, failure, cancellation, blocked work and requests for input to authorised subscribers.
Include stable references so recipients can fetch current records.
Exclude secrets and unnecessary task content.

Beax can route selected Orux events back to the brain or another authorised recipient.
Keep this integration optional. A standalone agent must recover its own outstanding work.
Prevent notifications about routine brain completion from repeatedly activating the brain.

The [current API](docs/api.md) provides per-execution change notifications.
They signal when to refresh state. They cannot guarantee replay of every transition.
The design needs durable delivery or explicit reconciliation for missed work and interactions.

## Management through Bash and JSON-RPC

Give the brain the ordinary Shell tool and an authorised connection to Orux.
Use the CLI for common operations and JSON-RPC for direct access to structured contracts.
Supply a built-in Orux skill describing discovery, permissions, safe retries and common operations.
Avoid a parallel collection of management tools that only the brain can use.

The brain should have broad operational control within operator policy.

| Area | Intended operations |
|---|---|
| Environments | Create, inspect, configure and retire environments within the current limits. |
| Workflows | Discover, inspect, draft, edit, validate, test, publish, restore and retire workflows. |
| Sessions | Create, discover, select, inspect and archive sessions. |
| Executions | Submit work in a selected session, inspect progress, cancel and respond to requests. |
| Memory and skills | Maintain knowledge, working records and reusable guidance. |
| Attention | Manage reminders, subscriptions and follow-up commitments. |
| Credentials | Inspect effective authority and delegate narrower access to environments or integrations. |
| Operations | Inspect resource use, failures and execution history within authorised scope. |

Prefer existing [JSON-RPC methods](docs/api.md) such as `session/start`, `run/submit` and `workflow/manage/{action}`.
The table describes desired behaviour. Some operations still need API support.

**Current limitation.** The [tool guidance](docs/tools.md) prohibits workflow invocation from Shell or Python.
The current API gives authenticated management clients the same permissions.
Giving the brain the existing server token would bypass intended controls.

Keep that restriction until Orux can attribute requests and enforce the same limits through every entry point.
A Shell submission must preserve authority, lineage, cancellation semantics and usage accounting.
Repeated submissions must respect concurrency and spending limits.
An agent cannot reset its budget by starting another execution.
Avoid waiting synchronously for work queued behind the caller in the same session.

## Scoped bearer tokens

Use ordinary bearer authentication for the CLI, JSON-RPC and REST.
Orux enforces permissions centrally on each request, including requests over an existing WebSocket.
A token identifies a grant. The runtime also checks the target resource and the requested operation.

| Example | Appropriate authority |
|---|---|
| Operator | Administer the instance and recover protected configuration. |
| Brain | Manage ordinary resources within operator policy. |
| Reporting workflow | Read selected execution summaries without cancellation or credential access. |
| Beax destination | Submit permitted input to the designated workflow and session. |
| Research environment | Read approved resources without creating further tokens. |

### Token lifecycle

The following method names illustrate a proposed JSON-RPC interface.

| Method | Purpose |
|---|---|
| `token/current` | Report the caller's effective permissions and expiry. |
| `token/create` | Issue a narrower grant when the caller has explicit issuance permission. |
| `token/list` | List visible token identifiers and metadata. |
| `token/inspect` | Inspect scope, parent, expiry and revocation status. |
| `token/revoke` | Revoke a grant and its descendants. |

A child token cannot exceed its parent's effective authority or expiry.
Apply parent restrictions and revocation to descendants.
Record issuance, use and revocation without recording bearer values.
Listing and inspection must never return stored secrets.

The brain can request a scoped grant and bind its identifier to an authorised environment.
Orux can supply a short-lived credential through `ORUX_TOKEN` when starting a command.
Keep secret values out of workflow definitions, prompts, transcripts and ordinary logs.
Any process receiving the variable can read it. Limit the credential accordingly.

Independent work needs authority that survives the initiating command.
A proposed approach separates a durable environment grant from each temporary execution credential.
The runtime derives credentials from the current grant when work starts.
Temporary credentials cannot create durable authority beyond their own limits.
Define who can establish those durable grants before enabling unattended issuance.

### Prevent indirect escalation

Apply the caller's effective restrictions across calls, delegations, API submissions and token creation.
Intersect those restrictions with operator policy, workflow grants and target resource limits.
Check actual capabilities, including workspace paths, write access, networking, credentials and tools.
Two networked sandboxes can have different authority.

- A sandbox cannot select host execution, even through an intermediate workflow.
- An offline task cannot obtain network access through another session.
- A workflow cannot attach a more powerful token by guessing its identifier.
- A restricted caller cannot publish code into a privileged workflow or reconfigure a privileged trigger.
- A session identifier, execution reference or parent relationship grants no permission by itself.
- A request for assistance carries information. The recipient independently verifies authority and intent before acting.

Preserve restrictions when work resumes later or starts from a scheduled trigger.
Reject incompatible requests explicitly. Never silently fall back to a more privileged environment.

## Host and sandbox execution

Retain one Shell interface with two execution options.

| Option | Behaviour |
|---|---|
| Host | Commands use the designated operating system account and its accessible files, programs, credentials and network. |
| Sandbox | MXC enforces the selected filesystem, process and network restrictions. |

The operator determines which options the brain can use.
The brain chooses an authorised environment when creating a session.
It can create a more restricted environment for unfamiliar scripts or external content.
An existing session retains its environment. A policy change must not silently widen access.

Native Shell access has a direct consequence for self-management.
An account that can edit the Orux database or read the operator token can bypass API restrictions.
Scoped tokens alone cannot protect those resources.

A deployment that requires enforced operator control must isolate protected resources from the Shell account.
Separate service and execution identities provide one possible arrangement.
Protect configuration, executable files, service definitions, credentials and writable paths that affect service startup.
A shared account with unrestricted access places those resources within the agent's trust boundary.

## Learning through workflows

Memory preserves what the agent learned. Skills explain procedures. Workflows encode repeatable behaviour.

For example, the developer repeatedly checks requirements, provisions a sandbox and gathers test evidence.
The brain can inspect the workflow catalogue, create a draft or revise an existing procedure.
It can validate the graph, test representative inputs and compare execution results.

Draft tests can invoke real tools. Apply the same resource controls to testing and production runs.
Record the author, rationale, evidence and previous revision for each publication.
Preserve pinned revisions for existing work.

The proposed default allows automatic publication of agent-managed workflows within existing authority.
Protect operator-managed definitions and the active brain from unilateral changes.
A revised workflow must not acquire new privileges through an existing assignment.
Operators need a visible revision comparison and a recovery path.

## Reference deployment on xin-developer

This example describes one operator's policy. Orux must remain useful outside software development.

- The operator runs one developer instance under a dedicated deployment on `xin-developer`.
- The brain uses GitHub CLI to read issues, manage discussions and coordinate pull requests.
- The workstation keeps local copies of `agents` and `operations`. Product repositories stay in development sandboxes.
- GitHub events reach Beax through Cinx. Beax submits relevant events to the brain.
- The developer maintains one persistent session per issue or feature.
- Relyx selects local or cloud capacity when the developer requests a Codex environment.
- Docker supplies GitHub and model credentials separately for each deployment location.
- The developer keeps a remote working branch and pushes checkpoints during implementation.
- Before an intentional pause, the developer verifies that the remote branch contains the latest checkpoint.
- When a push fails, the developer reports the risk of losing uncommitted or unpushed changes.
- The developer can post comments and push agent-owned branches within repository permissions.
- Independent review and operator approval govern changes to the main branch. Releases and deployments require separate authority.

Assume every development environment can disappear between tasks.
A replacement must recover from the task session, GitHub records and the remote branch.
Record the last verified commit and any known gap since that checkpoint.
A successful sandbox task alone cannot establish delivery.

## Design checks

These scenarios define expected behaviour for evaluating the design.

| Scenario | Expected observation |
|---|---|
| A new operator starts a conversation. | The default brain responds without requiring the operator to author a workflow. |
| No event or commitment needs attention. | The instance remains idle without inference calls. |
| A discussion arrives during implementation. | The brain handles the discussion before implementation finishes. |
| Two channels discuss the same feature. | The agent relates both conversations to one task and replies through the correct channel. |
| Beax retries an accepted request. | The agent recovers the existing receipt and avoids duplicate work. |
| The brain revision changes during a task. | The new revision can discover outstanding work and promised follow-ups. |
| A restricted workflow selects a host session through JSON-RPC. | Orux rejects the request and records the decision. |
| An operator revokes a parent grant. | Orux rejects subsequent descendant requests, including requests on open connections. |
| A delegated task needs human approval. | The brain routes the request and continues other work without approving it. |
| A cancellation races with completion. | The agent reports the confirmed outcome and reconciles external effects. |
| A sandbox disappears after a checkpoint. | A replacement resumes from the verified remote commit. |
| An edited brain repeatedly fails. | The operator can restore a working revision independently. |

### Memory and attention checks

| Scenario | Expected observation |
|---|---|
| Two tasks alternate frequently. | Each resumes with the correct objective and tool history. Switching alone never triggers compaction. |
| A quiet period and a busy period have the same duration. | Competing activity increases pressure on unused contexts. Idle time causes no inference. |
| A new context would exceed capacity. | The brain reduces detail or retires eligible contexts before admission. It defers safely if neither succeeds. |
| Reflection fails or a message arrives during compaction. | The original evidence survives. A retry preserves new turns and avoids duplicate learning. |
| A promise outlives its context and a restart. | A matching event reconstructs the task. A duplicate event cannot cause a second confirmed reply. |
| An overdue prediction lacks evidence. | The brain investigates and preserves uncertainty. It never infers failure from silence alone. |
| A successful action contradicts a confident prediction. | Reflection can revise the belief while retaining the original prediction and observation. |
| An agent publishes a revised document schema. | Existing documents retain their interpretation. Invalid new payloads fail validation. |
| A document changes while its embedding job runs. | Lexical search sees the edit immediately. Semantic search excludes the obsolete vector. |
| An embedding provider stops responding. | Exact and lexical queries remain available. Callers can detect incomplete semantic results. |

## Open design questions

- Which context limits, fading weights and reflection thresholds work best on representative workloads?
- What retrieval budget and ranking policy give useful recall on a Raspberry Pi?
- Which stimulus fields and return values must every brain revision support?
- How should Orux prioritise urgent messages while avoiding starvation and duplicate responses?
- Which memory records need retention limits, deletion controls or explicit operator review?
- How should the runtime reconcile missed events without requiring Beax or continuous inference?
- How should durable grants, execution credentials and revocation interact with work already in progress?
- Which host isolation options can preserve administrative control on a small Linux installation?
- How should operators approve existing workflows and credentials during an upgrade?
- Which activities can support safe pause, resume or new instructions during execution?

The [current workflow guide](docs/workflows.md), [environment guide](docs/environments.md) and [API reference](docs/api.md) describe existing behaviour.
Use those references for current installations.
