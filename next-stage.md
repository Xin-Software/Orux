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
| Session | A session preserves context for related work across executions. |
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
4. It records decisions, outstanding work and any promised follow-up.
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

A permanent identity needs durable records beyond model conversation history.
Orux already scopes [Managed Agent history](docs/capacity.md) to a session, workflow revision and activity.
Changing the brain revision must preserve responsibilities even when the new activity cannot reuse the old history.

| Information | Authoritative record |
|---|---|
| Identity, duties and limits | The operator maintains protected instructions and policy. |
| Project requirements and decisions | The project maintains issues, documentation and acceptance evidence. |
| Current responsibilities | The agent maintains a durable register of work, commitments and dependencies. |
| Detailed reasoning and conversation | Sessions preserve task context, relevant messages and decision summaries. |
| Execution facts | Orux records execution identifiers, revisions, outcomes and outstanding interactions. |
| Reusable knowledge | Memory records findings with their source and scope. |
| Repeatable behaviour | Versioned workflows and skills describe procedures. |

The brain retrieves relevant records for each decision.
It should answer “What am I working on?” without loading every transcript.
Summaries should link to evidence so the agent can check stale or conflicting information.

### Routing a conversation

The brain owns routing decisions across projects.
Known identifiers provide evidence for those decisions.
An issue, pull request, branch and Chat thread can all refer to one feature.
A conversation can also concern several features.

For example, Products asks whether cloud expiry can interrupt a task.
The brain checks recent discussions and the work register.
It can associate the question with an existing recovery issue or ask which project Products means.
It should preserve the original reply destination even when it consults another session.

Use one persistent task session per issue or feature for the developer deployment.
Keep secondary references to that session instead of creating duplicate tasks for each channel.
Other deployments can choose different grouping rules.

An illustrative work record follows.

```yaml
work: Xin-Software/Relyx#42
session: relyx-42
branch: agent/42-sandbox-recovery
pull_request: Xin-Software/Relyx#48
conversations:
  - chat:products/recovery
execution: implementation-123
state: waiting_for_input
next_action: Confirm the recovery requirement with Products.
commitments:
  - Report verification results to Products.
```

Treat the register as an index. Refresh external facts before making consequential decisions.
After restart, reconcile outstanding executions and pending interactions against their authoritative records.

## Concurrency and supervision

Use one primary coordination session by default.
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

## Open design questions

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
