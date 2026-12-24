[Developer guide](development.md) · [Documentation](README.md)

# Orux engineering architecture

Start at Cylon `concept:engineering/overview` for the durable invariants and their source references. This page provides a source-oriented map for contributors and module authors.

See [execution environments and session state](architecture/execution-environments.md) and [capacity accounting](architecture/capacity.md).

See the proposed [persistent memory and context architecture](architecture/brain-memory.md) for the brain design.

## Implemented architecture

The base and AI executables each compose one local service. Both use the same HTTP and RPC host, Elsa runtime and application ledger. The AI executable adds the AI module. The server reopens the paired Elsa and Orux databases on restart.

| Project | Responsibility |
| --- | --- |
| Orux.Core | Plain .NET execution contracts, resource metadata, grants, catalog and persisted authoring types. |
| Orux.Elsa | Native activities, descriptor discovery, definition import, bookmark handling and execution coordination. Its persistence dependencies are Core interfaces. |
| Orux.Persistence.Sqlite | Execution records, operational state and accounting. Commands share one write transaction when multiple records must agree. |
| Orux.Tools | Independently registered workspace tools, MXC process execution and containment. |
| Orux.Hosting | Shared bootstrap, transports, authentication, telemetry and wiring for the two databases. Owns the optional external delegation HTTP adapter. |
| Orux.AI.Module | Agent and inference activities, provider registration, model resolution and Agent Framework tool adapters. |
| Orux.Service and Orux.AI | The original deployment entry points. The base executable has no AI SDK dependency. |

The operator token controls the instance. The host checks [scoped grants](grants.md) for each integration request.
The stable ledger owner `local` survives token replacement.
The instance grants apply independently of the token. A route may narrow the resources available downstream. The application ledger persists that scope and enforces it when an activity uses a resource. The service owns credentials, published files, SQLite state and workflow drafts.

## Agent activation

The [brain workflow](brain.md) controls subject selection, recall, reasoning and reflection.
The host installs [the template](../src/Orux.Hosting/DefaultBrain.json) as an ordinary published design.
Elsa executes its branches and pinned workflow calls. SQLite stores evidence, obligations and replacement checkpoints.

The host validates isolation across the synchronous call graph before activation.
The engine keeps the same admission, model accounting and invocation rules for every revision.
A normal call retains the current activation. Delegation starts another lifetime with the original spending limits.
A suspended parent remains active until its children settle.
An empty inbox requires no inference.

Agent records derives authority from the running activation. The workflow cannot supply a different principal.
Orux binds each [integration grant](grants.md#approve-a-brain-for-beax) to a specific version and conversation scope.
Orux checks that scope when it accepts and dispatches the event.
Follow-ups retain the originating event, execution and subject independently of later conversation routing.

The workflow can checkpoint a decision before optional reflection.
A decision checkpoint permits settlement without repeating external actions.
A reflection checkpoint covers only evaluated evidence.
Learning receipts survive document deletion and prevent a retry from recreating forgotten content.

The operator can grant separate, revision-specific [procedure authority](managed-publication.md).
The trial path stages a draft as a pinned revision and invokes it through the ordinary child execution mechanism.
Orux compares typed results and checks the exact tested revision before publication.
Activation of a protected brain always requires an operator.

## Writing a module

The executable supplies compiled `IOruxModule` instances. Each registers resources and dependencies in `Configure` and native activities in `RegisterActivities`. Install local tools before the AI module that adapts them. Provider integrations supply their own factories. All inference goes through the resource-accounting client. External dispatch uses a configured HTTP contract with no Orux Runtime implementation dependency.

Keep deterministic activities, inference and attachment operations in process.
Use native callable assignments for child workflows.
Extensions must route workflow processes through [governed MXC dispatch](architecture/execution-environments.md#execution-boundary).
Use existing registered tools in workflow composition. Orux provides no public arbitrary process launcher.
Use [executable definitions](tools.md#register-a-specific-executable) for fixed argument vectors. Never start host processes from activities or tools.

Use `AddAuthorableActivity<T>` for a module activity. The editor discovers its version, typed inputs, defaults and outcomes from the native Elsa descriptor and the server adds any grant requirement. Bounded strings, booleans and ranged integers are supported. [Qualification module](../tests/qualification/ModuleAuthoring/ManifestModule.cs)

The row design separates presentation, execution, data and cancellation relationships. Publication produces a native token-based Elsa flowchart. Module authors implement `ModuleActivity<TInput,TResult>.Evaluate` using ordinary successful CLR values. Common activity infrastructure handles operational Failure and Cancelled before substantive module logic. Public schemas describe successful types. Provider and tool adapters use `DynamicModuleActivity` where their selected resource determines the contract. Run values live in individually addressed native Elsa variables. Operational envelopes preserve successful values, Failure and Cancelled; missing slots remain distinct from successful null. Native execution-turn commits persist the variables, and a strict persistence adapter rejects malformed state.

## Compiling operational continuations

`ControlFlow` analyses the bounded acyclic execution graph. Kahn ordering includes authored handlers so a cycle through one fails publication. Bindings and cancellation subscriptions never schedule work. Loop iterations are separate callable invocations. A weak cache ties the plan to the immutable design loaded for a revision.

For each row in reverse order, intersect the post-dominator sets of its application successors and add the row itself. All Returns lead to a synthetic `$finish` whose set contains only itself. Strict post-dominators form a chain, so the member with the largest suffix set is uniquely nearest. Every multi-application-port selector except Parallel gets this boundary unless it declares an operational handler. Race applies the rule only to its winner's output. The calculation excludes both handlers and inferred edges. A direct shared target works and partial convergence falls through to the next common point. This skips the control-dependent work without choosing a branch. [Post-dominance and control dependence](https://charithm.web.illinois.edu/cs526/sp2022/lec4.pdf)

A region consists of paths from the split up to its boundary. Shared tails are legal because no branch-local state is imported. A canonical single-entry region tree would impose unnecessary constraints on shared subgraphs. Dominance of a fork over a candidate Join is checked by reachability with the fork removed. A second post-dominator calculation includes operational edges to prove convergence on every branch. Strict Join additionally requires distinct, exhaustive producer groups. A shortcut into Join or Race cannot supply a selected producer. Merge rejects independent parallel activations. Race coalesces winners while losing work remains subject to concurrent variable checks. [Program Structure Tree](https://doi.org/10.1145/178243.178258) and [workflow-net soundness](https://doi.org/10.1007/s00165-010-0161-4)

Native publication emits an internal `operational` connection only for a real target. Import reconstructs authored settings and verifies the exact derived connections. Native operational slots hold the envelope. Restoration checks declarations, selection and continuation identities. Execution records retain origin, delivery and recovery independently of optional payload evidence. The exit uses the same outstanding-work checks and operational reply as Return, without scheduling an application Return. During a resume callback Elsa still lists the consumed auto-burn bookmark. Intrinsic completion clears it only when it is the sole bookmark and both its ID and owning activity instance match the current resumption. A bypass that crosses separate Race waits suspends at the source on the existing settlement bookmark, retaining the unsuccessful value in its native slot until delivery. Authored paths still require explicit settlement. Native faults, invalid state and uncertainty stay under native recovery rules.

Forward data flow intersects alternatives and combines guaranteed Join groups. Successful bindings exclude operational-only predecessors. Recovery and its auxiliary settings use facts guaranteed even on unsuccessful paths. A successful recovery re-establishes its own output. A derived route inherits the source scope and clears capabilities if any bypassed application edge narrows access. Explicit routes use their own existing grant checks. Parallel retains fan-out so each branch can recover and contribute independently.

Settlement is invocation-wide. One may-have-outstanding-work flag per node suffices because a Wait checks all active work and children. Propagate this flag across a derived edge when the destination still guarantees an authored wait. A further bypass may skip that wait. Otherwise settle before delivery. Passive inferred waits are identified by the exact activity instance holding a settlement bookmark. The dispatcher resumes them one at a time after other bookmarks clear, rechecking work after each delivery. Join still requires all native contributions. Restoration requires a pending inferred slot to be unsuccessful, unselected and backed by its settlement bookmark. A delivered slot must agree with the selected port and the exact downstream source set. Unknown native slot entries fail restoration.

The catalogue holds immutable designs in a bounded revision cache. Repeated execution uses the same weakly keyed analysis while the design is resident. Eviction and reload can rebuild it. The application post-dominator sets are temporary. The retained execution sets can grow quadratically within the 64-row and 32 KiB native definition limits.

## Execution and recovery

A session holds interaction state independently of workflows. A run pins one published revision at admission. An invocation associates two runs with the calling activity occurrence. Child runs have independent Elsa instances, isolated session contexts, interactions, evidence and grants. The ledger intersects resource grants at execution time and accounts for usage across the tree. Callable blocks and model tools share the same admission and delivery contract. [Callable workflows](workflow-invocation.md)

One writer coordinates the application transactions for idempotency, admission, child edges, journal entries, resource consumption and session advancement. Elsa persists instance and bookmark state separately. Recovery checks the exact workflow revision and independent evidence. When Elsa retains an already consumed delivery bookmark, the parent becomes uncertain and the child result remains inspectable. [Back up and restore](administration.md#back-up-and-restore)

### Commit and recovery rules

`SqliteWriteContext.Write` owns the connection lock, transaction and revision increments.
Nested operations use that writer directly.
Rollback discards pending revisions and notifications.
After commit, the writer releases the lock before it signals workers and active cancellation tokens.
A callback can delay its caller. Failure cannot reverse success or skip other signals.
Signals can arrive late, arrive out of order or disappear during process termination.
Workers poll the ledger and recovery reads durable state.
An outbox would duplicate these hints. Never use a hint to deliver an external effect.

Callable inputs come from the immutable admission prompt and exact workflow pin.
The reader JSON-encodes plain strings and preserves schema input bytes.
Terminal results, invocation identities and Elsa checkpoints retain their independent representations.

Keep the databases separate. The [original experiment](https://github.com/Xin-Software/xin-agent/blob/b808b3a0ebd3e69cc6b0ca108b4e1b665194c794/engineering/experiments/sqlite/README.md)
could enlist selected checkpoints. It could not cover earlier effects without holding a writer across execution.
[Issue 1](https://github.com/Xin-Software/orux/issues/1) retains the measurements and decision gates.

Run `python3 tests/persistence_amplification.py /absolute/path/to/Orux.AI` against both builds to compare storage.
The probe measures Orux table payloads, page allocation and logical WAL frames.
It uses fresh state and checkpoints between submissions. It cannot measure physical disk traffic.

## Trust model

The host administrator controls binaries, extensions, credentials, mounts and backend selection.
Compiled modules share host privileges. Review them as host code.
Only trusted host components and provider adapters should resolve credentials.
Keep secrets outside grants, logs and workflow inputs.

Treat workflow definitions, API requests, model output, workspace files and provider replies as untrusted inputs.
The host authenticates requests. The server validates definitions, checks publication and enforces grants at use.
The web client checks reply envelopes and correlation. Its editor cannot grant authority.
A model can propose a tool call. Governed dispatch checks the assignment and budgets before execution.
Resource grants limit authority. They cannot establish that an authorised command serves the user's intent.

Shell can run arbitrary code inside its mounts. Python helpers support cooperating callers.
Operating system containment enforces access. Administrators must protect mount topology and registered roots.
Treat writable workspaces, shared Git metadata and persistent homes as possible sources of executable content.
Consumers coordinate external writes to files, APIs and databases.
Session reconciliation cannot undo those effects.

## Compatibility

Only the explicit typed workflow representation is accepted for publication. Workflow Input and Return implement independently declared input and terminal outcome contracts. Obsolete pre-release native definitions and string workflow authoring are not migrated; recreate development state and templates. Extension assemblies must rebuild against .NET 11/C# 15 and the typed module API. The integration namespace is `Orux.Workflows`.

An Agent awaiting workflow tools persists its in-progress framework session with its Elsa bookmark. Exact callable revisions, authority and original tool-call identifiers survive recovery. Workflow history consists of completed turns; provider and model selection belongs to individual activities.

Orux stores each pinned design and its execution fingerprint in SQLite and the published JSON file.
The revision ID identifies that complete document. Elsa compiles the design into a native flowchart.
Orux verifies the generated flowchart against its pinned fingerprint before import.
The revision inspection command returns the design and the generated flowchart.

Historical pins live in SQLite. A host retains the installed capability metadata, the active workflow-to-version map and a bounded FIFO of validated revisions. An evicted pin is retrieved by exact content hash. Eviction performs no database writes. Active callable discovery and exact historical binding resolution both pass through the resource and publication checks at invocation. Custom implementations of the definition store must support exact-version body and publication lookups and lightweight active-file references.

Extensions built against the earlier inference provider interface must implement `Prepare(ModelConfig)` and rebuild. This validates the configuration and returns a client factory and revision suffix for the configured alias. Resource discovery uses validated metadata. The first authorised use constructs the client once, concurrent calls share it, and host shutdown disposes it. A construction failure remains scoped to that alias until restart. HTTP request failures on an initialised client retain the ordinary per-request handling.


## Elsa persistence

Elsa’s management and runtime stores use `Elsa.Persistence.Dapper` 3.11.0 with its SQLite connection provider and FluentMigrator. Orux’s application ledger continues to use its own SQLite transactions. In this provider version Elsa serializes the parent instance ID inside `WorkflowState` and uses a relational column for its parent filter. A branch-local migration adds an indexed virtual column derived from the serialized ID. Native parent queries work across suspension and restart. Extensions reading a returned Elsa entity should use `instance.WorkflowState.ParentWorkflowInstanceId`. The pinned provider’s top-level `instance.ParentWorkflowInstanceId` projection omits that value. Orux’s public execution tree uses the ledger. Recheck this workaround when changing Elsa versions.

## Installed configuration and inference bindings

The shell entry point delegates administration to the selected self-contained host. Tomlyn parses versioned server configuration. Compiled modules declare configuration fields, defaults, credential references and validation through `IConfigurableModule`. A module binds its own options from `IConfiguration`. Protected credential values enter only the trusted service configuration and redaction registry.

The AI module registers named adapters through `INamedInferenceProvider`. Providers describe authentication, discovery, model capabilities and client construction. Adapters may validate activity-owned `providerOptions`; built-in connections accept the documented shared inference settings. A connection revision identifies its adapter, endpoint and credential reference. The grant key is `provider/NAME`. The bounded client cache leases one client per connection and model, and evicts idle clients. The Elsa activity records the resolved binding; the application ledger independently pins each connection revision used by a session. Neither admission nor accounting depends on the model discovery cache.

Native workflow resumes use Elsa 3.11's instance-locking runtime client with its local file lock provider. This serializes human and background-bookmark resumes before they load the same persisted instance. Orux remains a single-host SQLite server; no cluster service is required.

## Execution history ownership

Orux owns first-class execution and occurrence records, while Elsa owns scheduling, working memory and durable engine state. Activity/tool budgets, session-mutation receipts and model-attempt correlation are independent of optional payload evidence. Native diagnostic history is disabled by default through the installed log-sink extension points; bookmarks, variables, workflow instances and background receipts remain enabled.

Elsa Dapper has no shared cross-store commit transaction: persisted record observations, native checkpoint confirmation and operational settlement remain distinct facts.
