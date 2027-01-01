[Developer guide](development.md) · [Documentation](README.md)

# Orux engineering architecture

Start at Cylon `concept:engineering/overview` for the durable invariants and their source references. This page provides a source-oriented map for contributors and module authors.

See [execution environments and session state](architecture/execution-environments.md) and [capacity accounting](architecture/capacity.md).

See the proposed [persistent memory and context architecture](architecture/brain-memory.md) for the brain design.
See [native memory navigation](architecture/native-navigation.md) for the optional graph installation and its verification.

## Implemented architecture

The base and AI executables share the HTTP and RPC host, workflow runtime and a single SQLite database, `orux.db`. The AI executable adds inference providers and activities. HTTP and WebSocket execution queries share parameter validation and dispatch in `ExecutionRecordPages.ExecutionRecord`.

| Project | Responsibility |
| --- | --- |
| Orux.Domain | Aggregates, value types, validation, state transitions and domain events. |
| Orux.Contracts | Request and response types and read projections, including sessions, documents, grants, usage and execution records. |
| Orux.Application | Handlers, buses, runtime interfaces, catalog, schemas, workflow design and transactional event dispatch. |
| Orux.Tools | Workflow scheduling, module activity registration, local workspace tools, MXC execution and containment. |
| Orux.Persistence.Sqlite | SQLite connections, schema, transactions, aggregate persistence and Dapper projections. |
| Orux.Service | Base executable without AI SDK dependencies. |
| Orux.Hosting | Shared bootstrap, transports, authentication, telemetry and wiring for the SQLite writer. Owns the optional external delegation HTTP adapter. |
| Orux.AI | Agent and inference activities, provider registration, model resolution and Agent Framework tool adapters. |

The operator token controls the instance. The host checks [scoped grants](grants.md) for each integration request.
The stable ledger owner `local` survives token replacement.
The instance grants apply independently of the token. A route may narrow the resources available downstream. The application ledger persists that scope and enforces it when an activity uses a resource. The service owns credentials, published files, SQLite state and workflow drafts.

## Agent activation

The [brain workflow](brain.md) controls subject selection, recall, reasoning and reflection.
The host installs [the template](../src/Orux.Hosting/DefaultBrain.json) as an ordinary published design.
The Orux scheduler executes its branches and pinned workflow calls. SQLite stores evidence, obligations and replacement checkpoints.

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

Use `AddAuthorableActivity<T>` for a module activity. The editor discovers its version, typed inputs, defaults and outcomes from the registered activity descriptor and the server adds any grant requirement. Bounded strings, booleans and ranged integers are supported. [Qualification module](../tests/qualification/ModuleAuthoring/ManifestModule.cs)

The row design separates presentation, execution, data and cancellation relationships. Publication pins a typed Orux graph. Module authors implement `ModuleActivity<TInput,TResult>.Evaluate` using ordinary successful CLR values. Common activity infrastructure handles operational Failure and Cancelled before substantive module logic. Public schemas describe successful types. Provider and tool adapters use `DynamicModuleActivity` where their selected resource determines the contract. Run values live in individually addressed checkpoint slots. Operational envelopes preserve successful values, Failure and Cancelled. Missing slots remain distinct from successful null. Native execution-turn commits persist the variables, and a strict persistence adapter rejects malformed state.

## Compiling operational continuations

`ControlFlow` analyses the bounded acyclic execution graph. Kahn ordering includes authored handlers so a cycle through one fails publication. Bindings and cancellation subscriptions never schedule work. Loop iterations are separate callable invocations. A weak cache ties the plan to the immutable design loaded for a revision.

For each row in reverse order, intersect the post-dominator sets of its application successors and add the row itself. All Returns lead to a synthetic `$finish` whose set contains only itself. Strict post-dominators form a chain, so the member with the largest suffix set is uniquely nearest. Every multi-application-port selector except Parallel gets this boundary unless it declares an operational handler. Race applies the rule only to its winner's output. The calculation excludes both handlers and inferred edges. A direct shared target works and partial convergence falls through to the next common point. This skips the control-dependent work without choosing a branch. [Post-dominance and control dependence](https://charithm.web.illinois.edu/cs526/sp2022/lec4.pdf)

A region consists of paths from the split up to its boundary. Shared tails are legal because no branch-local state is imported. A canonical single-entry region tree would impose unnecessary constraints on shared subgraphs. Dominance of a fork over a candidate Join is checked by reachability with the fork removed. A second post-dominator calculation includes operational edges to prove convergence on every branch. Strict Join additionally requires distinct, exhaustive producer groups. A shortcut into Join or Race cannot supply a selected producer. Merge rejects independent parallel activations. Race coalesces winners while losing work remains subject to concurrent variable checks. [Program Structure Tree](https://doi.org/10.1145/178243.178258) and [workflow-net soundness](https://doi.org/10.1007/s00165-010-0161-4)

The scheduler validates declared slots, selected outcomes and operational continuation sources on restore. A resumed visit consumes its own bookmark. Inferred propagation across Race waits retains the operational value until outstanding work settles. Authored paths still require explicit settlement.

Forward data flow intersects alternatives and combines guaranteed Join groups. Successful bindings exclude operational-only predecessors. Recovery and its auxiliary settings use facts guaranteed even on unsuccessful paths. A successful recovery re-establishes its own output. A derived route inherits the source scope and clears capabilities if any bypassed application edge narrows access. Explicit routes use their own existing grant checks. Parallel retains fan-out so each branch can recover and contribute independently.

Settlement is invocation-wide. One may-have-outstanding-work flag per node suffices because a Wait checks all active work and children. Propagate this flag across a derived edge when the destination still guarantees an authored wait. A further bypass may skip that wait. Otherwise settle before delivery. Passive inferred waits are identified by the exact activity instance holding a settlement bookmark. The dispatcher resumes them one at a time after other bookmarks clear, rechecking work after each delivery. Join still requires all native contributions. Restoration requires a pending inferred slot to be unsuccessful, unselected and backed by its settlement bookmark. A delivered slot must agree with the selected port and the exact downstream source set. Unknown native slot entries fail restoration.

The catalogue holds immutable designs in a bounded revision cache. Repeated execution uses the same weakly keyed analysis while the design is resident. Eviction and reload can rebuild it. The application post-dominator sets are temporary. The retained execution sets can grow quadratically within the 64-row and 32 KiB native definition limits.

## Execution and recovery

A session holds interaction state independently of workflows. A run pins one published revision at admission. An invocation associates two runs with the calling activity occurrence. Child runs have independent checkpoints, isolated session contexts, interactions, evidence and grants. The ledger intersects resource grants at execution time and accounts for usage across the tree. Callable blocks and model tools share the same admission and delivery contract. [Callable workflows](workflow-invocation.md)

A single writer coordinates admission, invocations, resource use, session changes and checkpoints. Each run retains the exact workflow revision it started with. If a checkpoint still contains a consumed child delivery, Orux marks the parent uncertain and preserves the child result for inspection.

### Application commands and queries

The external API, workflow activities and command channel send typed requests to Orux.Application.
Keep protocol parsing in the adapters. Never accept caller identity from the request body.
The operator and shell can read the same records with different visibility and page limits.
The external API checks bearer grants before dispatch. Memory search checks the scope again under the writer lock.
Workflow search retains its embedding and graph options. Shell search returns notes and personal document summaries.

CommandBridge verifies the peer and supplies the run and call identifiers.
ShellRequests accepts only the nine command channel methods.
The tool handler checks the active brain, session, call, execution policy and tool permission on each request.
It holds the writer lock through dispatch. Only a live call can obtain the shell scope.
Keep each response independent so a script can inspect a result before it requests another operation.

Workflow activities and shell commands use the same forecast transaction for targeted predictions.
The shell binds the forecast to its call. A workflow can register a prediction before that call starts.
Delegation checks the task permit and pinned environment before it admits a child.
A rejected attempt closes only its own forecasts. Root submission retains its separate admission rules.
Never route command channel requests through the operator dispatcher.

### Telemetry

Orux leaves OpenTelemetry tracing and metrics off by default.
Set `telemetry.endpoint` or `OTEL_EXPORTER_OTLP_ENDPOINT` to enable OTLP export.
Set `OTEL_SDK_DISABLED=true` before startup to disable it even with a configured receiver.
Local workflow evidence, usage accounting and recovery records remain available.

### SQLite stores and mappings

Domain and Contracts are independent projects. Neither project depends on other Orux assemblies.
Application defines reader and store interfaces. SQLite implements both on the same connection.
Query handlers request read-only ports or focused application readers.
SQLite maps rows to contracts. Application readers combine projections when a request needs policy or several sources.
Share these readers directly with commands that need the same checks. SQLite synchronizes compound reads through `IProjectionScope`.
Document search releases the lock between vector pages. It checks revisions again before returning matches.
Use `IStorageStatistics` to read page counts and storage limits.
A reader can project directly into a response contract or return typed inputs for application policy.
Commands load the state they need, apply domain rules and save the changes in the command transaction.
Keep the SQL, row mapping and index updates in SQLite. Keep catalog and authorization decisions in Application.

- `IRunReader` returns owner-scoped projections. Details include checkout state and the completion reason.
  Lists contain the latest 100 runs. They omit results larger than 64 KiB and mark the omission.
- `IRunDispatchReader` supplies scheduler and recovery projections. Selection for dispatch runs inside the command transaction.
- `IRunStore` loads, inserts and saves `Orux.Domain.Runs.Run`. It checks ownership and the original state before updating.
  The aggregate contains the pinned input. It excludes execution history, checkout details and response previews.

- `ISessionStateStore` loads a session for an owner. Label changes preserve workspace and environment pins.
- `IMemoryStore` saves the note, revision history and search entry together. A forgotten note retains its revision.
- `IDocumentStore` updates document versions and search indexes. The domain checks identity, links and revision conflicts.
- `IWorkflowStore` assigns a global draft revision after the domain checks the editor's expected revision.
- `IUsageStore` records each settlement and its evidence. A repeated report must match the original counts.

Stores expose typed values and operations. A missing row can return null. Existence checks return booleans.
Keep each multi-table write inside its owning store. A reader must never reserve work or stage a publication.
Use the domain to decide whether a transition is legal. Keep conditional updates in SQLite to detect stale changes.

- `DiscoveryWork` controls retry, discard, backoff and checkpoint advancement. A durable effect prevents replay.
- `CommitmentStatus` checks the conversation, expected state and evidence before delivery or evaluation.
- `SessionContext` protects branch ownership. The store saves each value and its revision together.
- `Balance` prevents clock changes from reopening an earlier accounting week.

Each SQLite store can use several partial class files. Each file identifies its table for the schema coverage test.
Tables for indexes, receipts and history support the owning operation. They have no independent aggregate lifecycle.
Application handlers never receive a database connection.

`SqliteLedger` owns the connection and checks the schema.
Hosting selects the modules and supplies their configuration. Each project registers its own services.
Hosting registers the catalog, profiles and active runs. Tools registers workflow execution.
SQLite registers stores and readers that share one writer. Application registers handlers and buses.
SQLite prepares the schema. Application then rebuilds dialogue links, releases idle checkouts and recovers environments in one transaction.
`SqliteDatabase.Open` connects an `ApplicationRuntime` to the SQLite connection. Production assemblies use public contracts.
Only the test assembly can access internals.
Each application runtime owns a service provider. It creates one instance of each runtime service on demand.
`RuntimeRegistration` lists shared services. Hosts share these instances and both buses with embedded callers.
Separate databases never share runtime instances. Keep the runtime dependency graph acyclic.
Inject each service directly. Extract a shared operation when two services need each other.
For example, checkout and workflow services signal the dispatcher through `RunSignals`.
Runtime services request specific readers, stores, buses and transaction capabilities through their constructors.
Keep the connection and service provider in startup code.
Use `ILedgerSynchronization` for operations that must serialize several calls, including commands.
Use `ITransactionPreview` for validation that checks tentative changes inside a command.
Routes and activities receive buses and the runtime contracts they need.
Embedded callers can use `ApplicationRuntime.Commands` and `ApplicationRuntime.Queries` directly.
Disposing a host provider must leave the database connection available to embedded callers.
Register discovery dispatch, brain guidance, shell requests, credentials and managed publications independently.
Keep scheduling and workflow execution contracts separate from client requests.
Dispose the runtime after its handlers finish.

### Application behaviour

Group application services by feature. Keep database composition in `Orux.Application.Composition`.
Use the command and query buses at the host boundary. Handlers share readers and operations directly.

| Feature | Responsibility |
| --- | --- |
| Accounting | Check operating and weekly allowances. Reserve usage and record evidence within one transaction. |
| Conversations | Select a subject, check capacity and replace the retained representation. |
| Recall | Index cues, traverse dialogue links and record the reminders shown to the agent. |
| Exploration | Check discovery workflows, schedule opportunities and record relationship changes. |
| Learning | Track task estimates and compare effort from retained experience. |
| Commitments | Plan commitments, settle deliveries and evaluate predictions. |

`ConversationFocus` checks representation levels and checkpoint ordering.
`UsageAttempt` enforces cumulative reservation limits. `ExchangeLink` checks relationship transitions.
Application services obtain the current state and coordinate writes.
Keep the previous prompt in the database's `PromptHistory` instance. Publish changes only after commit.

### Offline administration

The CLI opens a dedicated service provider without starting workers or creating a database.
`AddAdministration` selects the administrative handlers and `AddSqliteAdministration` supplies their store.
Status, checkpoint detection, integrity, checkout safety and type references go through the query bus.
Queries open existing databases read-only. Provider removal uses the command bus and checks references
under the SQLite write transaction before Hosting saves the configuration. Before the first database
exists, the offline lock protects the configuration change. SQLite cannot roll back a file replacement.

### Command and query dispatch

For embedded use, open the runtime with `using var runtime = SqliteDatabase.Open(path);`.
To attach a host, call `services.AddSingleton(runtime).AddOruxApplication();`.
Register middleware when you open the runtime. Use the optional `configure` argument.
Each attached host uses that pipeline. Host modules can still supply local workflow checkpoints.
Complete middleware, handlers and events synchronously while the database lock is held.
The writer discards tentative changes, revision updates and callbacks when a preview ends.
SQLite supplies the same writer for aggregate changes and the command transaction.
Registration discovers handlers in Orux.Application. Each request has one handler.
Group requests by capability. For example, use `Orux.Application.Runs.Commands` and `Orux.Application.Runs.Queries`.
Handlers call shared readers and domain operations directly. Do not dispatch another request from a handler.
The Run aggregate validates lifecycle changes. The scheduler loads the run and saves it with an original-state check.
Separate persistence ports cover run metadata, records, invocations, interactions, activities, workflow state, evidence and external operations.
Use the command and query buses for scheduling and model accounting. The dispatcher waits through `IRunWake`.
Use the request and handler contracts from `Xin.Libs.Framework`.
For ledger work, implement `ISyncCommandHandler` or `ISyncQueryHandler`.
These adapters return the result of `Handle` as a completed task.
Use a shared reader when several handlers need the same projection. Do not dispatch a query from another handler.
Learning conflict, related experience and discovery view requests record evidence. Send them through the command bus.
Use `ICommandBus` for changes and `IQueryBus` for reads. A grant check that records an audit entry is a command.
Keep the request and handler together by feature. Add shared database operations to the relevant store.
The runtime interfaces adapt scheduler, workflow and tool calls to the same pipeline.
Hosted and standalone calls share the database writer.
Send `AdmitRun` with a validated submission. Check `result.IsSuccess` before reading `result.Value`.
`Xin.Libs.Results` returns a default value for a failed result.
Call `Require()` at API boundaries to throw the original rejection with its status and code.

Each dispatch creates a scope. The shared command bus applies middleware in ascending order.
Orux wraps domain events in framework notifications. The domain has no framework dependency.
The unit of work owns the SQLite transaction. The event middleware runs inside it.
Use `IExecutionChanges` to mark affected projections. Use `ICommitActions` to defer notifications.
The writer releases the lock before it delivers notifications. A rollback discards pending notifications.
The writer holds a synchronous lock, so handlers must complete synchronously and avoid external work.
Handlers must never dispatch commands, resolve services or call other handlers.
Use a domain event for an independent consequence of a successful change.
The dispatcher drains each batch before processing events raised by that batch.
The framework must find an empty queue within 25 rounds or it aborts the command.

Admission checks the idempotency key inside the transaction. A matching retry returns the existing run.
Only a new root raises `RunAdmitted`. The objective handler skips brain activations.
Root admission checks the session policy. Child admission checks the parent and call limits.
Both paths use the same capacity rules and run creation code.
Cancellation stops queued work immediately. Running, resuming and suspended work enters `cancelling`.
The cancellation event updates related work and interactions inside the transaction.
After commit, the runtime signals active work. A retry can repeat that signal without repeating the state change.
A failed result, exception or cancellation before commit discards pending changes and notifications.
The writer updates run revisions and commits before it releases the lock and wakes the scheduler.
An error during commit leaves the outcome uncertain. A failed wake cannot undo the commit.
Queries dispatch directly to one read handler. They do not start a write transaction.

### Other ledger operations

The SQLite adapter shares one `SqliteWriteContext` across the stores participating in a command.
For example, `AdmitCallsHandler` admits children, binds forecasts and creates sessions in one transaction.
`DecisionJournal` records the decision. `CommitDispositionHandler` commits a disposition with its dialogue, checkpoint and outstanding obligations.
Keep post-commit notifications outside the transaction. Preserve the distinction between rollback and uncertain execution.
Workflow publication uses separate commands to stage the journal and finish publication.
The publisher replaces the file between these commands. Recovery can complete an interrupted publication.
Use `IRecoverableCommand` only for local changes or effects covered by a durable journal.

Keep SQL in the SQLite project. Use private row types for projections and aggregate reconstruction. Use named parameters for values.
Give computed columns explicit names. Use a projection with named properties for nullable results and SQLite expressions.
SQLite can report different column types for an empty result. Constructor binding can fail in that case.
The schema test includes application tables and virtual tables. SQLite owns the internal search index tables.

Use the query bus to read workflow definitions and the command bus to edit and publish drafts.
Queries share the same database as commands. They can see earlier changes inside the current transaction.
Keep the writer lock for the full lifetime of a streamed result. Materialize results before releasing it.

Session readers use `ISessionQueries`. Session creation and checkpoint staging use `ISessionCommands`.
Request only the session capability that the caller uses.
The session store validates resource grants and saves their revisions with the session.
A label change preserves omitted fields and does not advance the workflow context revision.

### Aggregate storage

During development, Orux accepts fresh databases and the current schema only.
Select a fresh state directory when the schema changes. Orux does not upgrade older databases.

Keep scalar data with its owner when both share a lifetime and a key.
Runs own policy pins, activation counts, the terminal reason, quiet state, remote status and execution limits.
Model attempts own usage, cache statistics, prompt diagnostics, output limits and action proposals.
The reported flag distinguishes a missing report from a report with unknown counts.
Dialogue positions belong to individual turns. Brain activations retain the pending decision and optional Discovery item.
Local calls retain command digests. Operating admissions retain lease completion.

Keep independent collections and histories separate. Charges, evidence, checkpoints and receipts have distinct lifecycle rules.
The provider snapshot marker distinguishes an intentionally empty provider set from missing information.
Do not infer permissions from an empty collection of provider revisions.

### Commit and recovery rules

`SqliteWriteContext.Write` owns the connection lock, transaction and revision increments.
Nested operations use that writer directly.
Rollback discards pending revisions and notifications.
After commit, the writer releases the lock before it signals workers and active cancellation tokens.
A callback can delay its caller. Failure cannot reverse success or skip other signals.
Signals can arrive late, arrive out of order or disappear during process termination.
Workers poll the ledger and recovery reads durable state.
An outbox would duplicate these hints. Never use a hint to deliver an external effect.

`WriteRecoverable` reports a rollback only after SQLite confirms it, before any commit attempt.
Use it only for database changes or effects covered by a durable recovery journal.
Learning uses one transaction for context changes, receipts and documents.
Procedure publication stages the journal before replacing the file.
If the audit rolls back, restart uses the journal to finish publication without repeating inference.

The dispatcher marks the run failed only when no unresolved effects remain.
An open inference, unresolved tool action or ambiguous child still makes the outcome uncertain.
A commit error or failed rollback provides no rollback guarantee.

Callable inputs come from the immutable admission prompt and exact workflow pin.
The reader JSON-encodes plain strings and preserves schema input bytes.
Terminal results, invocation identities and execution checkpoints retain their independent representations.

A single database allows a consistent SQLite backup. Also retain configuration, workflow files and workspaces. Use a fresh state directory for this branch. No automatic migration from the paired databases is provided.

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

An Agent awaiting workflow tools persists its in-progress framework session with its workflow bookmark. Exact callable revisions, authority and original tool-call identifiers survive recovery. Workflow history consists of completed turns; provider and model selection belongs to individual activities.

Orux stores each pinned design and its execution fingerprint in SQLite and the published JSON file.
The revision ID identifies the complete document, which contains `design` and `executionHash`.
The runtime verifies the hash of the serialized pinned design before execution.
Revision inspection returns the Orux design in both `design` and the compatibility field `native`.

Historical pins live in SQLite. A host retains the installed capability metadata, the active workflow-to-version map and a bounded FIFO of validated revisions. An evicted pin is retrieved by exact content hash. Eviction performs no database writes. Active callable discovery and exact historical binding resolution both pass through the resource and publication checks at invocation. Custom implementations of the definition store must support exact-version body and publication lookups and lightweight active-file references.

Extensions built against the earlier inference provider interface must implement `Prepare(ModelConfig)` and rebuild. This validates the configuration and returns a client factory and revision suffix for the configured alias. Resource discovery uses validated metadata. The first authorised use constructs the client once, concurrent calls share it, and host shutdown disposes it. A construction failure remains scoped to that alias until restart. HTTP request failures on an initialised client retain the ordinary per-request handling.

## Durable workflow execution

The scheduler stores active visits, slots, arrivals and bookmarks in `execution_checkpoints`. Each write compares the previous revision. A dispatch records execution before invoking activities, then saves suspension or completion. A process failure during execution can leave an uncertain run. Orux never holds the database transaction open across user code or external calls.

Executing and suspended checkpoints retain the full continuation. Terminal writes retain the workflow pin, revision, status, output and race winners. The runtime discards intermediate values, pending visits, bookmarks, join arrivals and settlement state in the same revision-checked write. Independent execution records and receipts remain available. Existing terminal rows keep their original representation until removed by normal retention.

## Installed configuration and inference bindings

The shell entry point delegates administration to the selected self-contained host. Tomlyn parses versioned server configuration. Compiled modules declare configuration fields, defaults, credential references and validation through `IConfigurableModule`. A module binds its own options from `IConfiguration`. Protected credential values enter only the trusted service configuration and redaction registry.

The AI module registers named adapters through `INamedInferenceProvider`. Providers describe authentication, discovery, model capabilities and client construction. Adapters may validate activity-owned `providerOptions`; built-in connections accept the documented shared inference settings. A connection revision identifies its adapter, endpoint and credential reference. The grant key is `provider/NAME`. The bounded client cache leases one client per connection and model, and evicts idle clients. The model activity records the resolved binding; the application ledger independently pins each connection revision used by a session. Neither admission nor accounting depends on the model discovery cache.

Background operations start after the suspension checkpoint commits. Each visit has a unique completion in `operation_receipts`. Restart consumes a saved receipt through its matching bookmark. A lost local operation without a receipt is interrupted or marked uncertain when effects are ambiguous. Orux does not replay it.

## Execution history ownership

Orux owns execution and occurrence records. Activity and tool budgets, session mutations and model attempts remain independent of optional evidence capture.

Execution records, successful checkpoint saves and operational settlement remain separate observations.
