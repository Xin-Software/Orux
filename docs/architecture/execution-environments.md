# Sessions and execution environments

## Synchronisation and reconciliation

Schema 8 makes the session workflow a preference. Only draft test sessions hold a special revision. Run admission and idempotency retain the actual workflow pin. Schema 7 databases with sessions require explicit archival and replacement. No workflow-local state is inferred to be shared during upgrade.

`SessionCheckouts` manages requests, generations and holders inside the caller’s transaction.
`RunStore` decides when to publish, refresh or retire contexts.
SQLite dispatch acquires session keys exclusively for the invocation tree. Workspace and environment keys track possible interference without excluding other sessions. The release transaction inspects every member, including dispatching turns, ambiguous intents and ordinary versus operational bookmarks. A quiet or completed root publishes to the session before relinquishing its key. Startup retries eligible releases. No lease deadline declares an external effect safe.

A context holds references to immutable JSON revisions, including schema, and the baseline references for this checkout. Missing rows and stored nulls are distinct. Initialisation and writes create new revisions. Managed checkpoints use a separate key space including workflow, version and activity. A new checkout refreshes root references. Outstanding nested and branch references retain their original baselines.

ControlFlow assigns branch paths in topological order until a common Join, Race or settlement barrier. Overlapping ownership is rejected. The native Loop body uses the owning activity's scope. Elsa schedules every visit. Mutation receipts protect repeated assignments. Reconciliation compares only changed references, detects duplicate writes across siblings, and applies the complete batch or none. A source and period receipt records each decision in the transaction that consumes a child, joins branches or publishes a checkout. Race uses the native winning source. Failed, cancelled and losing branches never merge into the enclosing view. Unconfirmed external work retains the existing uncertainty rules.

Independent child sessions are indexed by owning session and name. Creation, resource selection and scope intersection happen during native child admission. The nearest session-bearing ancestor selects storage. Resource grants, tree limits, cancellation and accounting still follow invocation ancestry. Child state publishes independently. The owner can inspect and close idle child sessions. No closure removes storage.

## Execution boundary

Shell and direct-project operations use the version locked Microsoft.Mxc.Sdk through IExecutionEnvironmentProvider. Discovery alone cannot enable tools. The provider requires a successful isolated Python probe. Linux uses the SDK's Bubblewrap backend, denies host configuration paths and omits the caller environment. Windows requests native ProcessContainer explicitly. Unavailable providers withhold the corresponding tools.

The provider starts a fixed Python entry point with isolated startup and a read-only library. Structured stdin selects the operation. Only Shell can pass a command to the interpreter. The runtime snapshot is informational. A narrowed directory excludes the persistent home, and delegated paths are checked before mounting. Shared Git metadata receives no implicit permission.

Use Spawn with concurrent bounded pipe reads. Cancellation, deadline or overflow requests Kill. Wait and both stream closures precede a settled result. An SDK fault without a confirmed result leaves the intent unresolved. No automatic replay is allowed. File access and network containment remain required. The supervisor starts the deadline before spawn.
It allows five seconds for cleanup after cancellation, deadline or overflow.
An expired wait leaves durable intent open, including direct project reads.
The SDK task retains its resources until cleanup ends. A stalled native call can outlive its caller.

MXC is the only containment path for workflow processes.
Offline storage registration runs a trusted host inspection script before any grant exists.
It cannot execute workflow commands.

The Shell policy cannot reproduce the former command runner's bounded temporary filesystem and process limits.
Shell also permits arbitrary commands under its grants.
Orux therefore removes package and command registration without translating their grants.
[Issue 7](https://github.com/Xin-Software/orux/issues/7) tracks the requirements for restoring these capabilities.

During root cancellation the dispatcher waits for active operation settlement. If a cancelled background receipt wins the native instance lock first, its owner bookmarks for native cancellation. It must not run a downstream Return while cancellation is pending. Branch cancellation continues to propagate normally.

### Host limits

[Linux cgroup v2](https://docs.kernel.org/admin-guide/cgroup-v2.html) supports CPU, memory, task and subtree termination controls.
[Windows job objects](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects) support process groups and resource limits.
Neither platform provides qualified per-command quotas through this integration.
A host needs delegated controls and process placement before untrusted code starts.
Attaching after spawn leaves a race. A service group also includes Orux and unrelated runs.
Temporary storage needs separate filesystem limits.
Use host capacity planning even when command deadlines and output limits apply.

## Qualification

Run scripts/qualify.sh and .github/scripts/qualify-environments.sh on a disposable Linux development host. The latter compares three reads with one composed Python operation and exercises direct worktree mounts, restart and process death. The Windows job runs session workflows on the native server. If ProcessContainer is absent it verifies fail-closed discovery. That result does not qualify Windows process containment. A supported Windows 11 host must also pass NativeShellTests before claiming native containment.

### Publication and lifetime

Observe publishes a successful session-bearing invocation in the same writer transaction as terminal state and record revision. This includes independent children. Release still requires a quiescent tree. The reconciliation receipt makes the subsequent release, consumption or startup check idempotent. Quiet suspension publishes and releases together. A crash after nested consumption can leave a native delivery uncertain. Never resubmit it to regenerate state.

Merge checks new keys against the destination workflow's declarations even when an uninitialised variable has no baseline row. Conflicts affect the participating nested batch. Independent sessions retain their own committed results. The test host uses connection-local triggers and the actual after-commit callbacks to kill the process either side of these boundaries. Run tests/session_recovery.py after a Debug solution build on Linux.

Terminal release of a completed, failed or cancelled tree removes its contexts and consumed reconciliation receipts. Indexed references protect both current values and baselines. Update and delete triggers discard a superseded revision only when neither reference exists anywhere. Suspended and unresolved trees retain their working state. This is incremental cleanup, with no retroactive purge of old runs or per-release VACUUM. Terminal release clears mutation result bytes and retains the run, visit and variable.
Empty text marks a retired receipt because even JSON null has a nonempty encoding.
Replay fails closed. Quiet suspension keeps the original value.
Run records and external operation receipts remain separate.


### Authority and startup cost

The pinned assignment determines the selectable metadata. Model schemas nest the projected application arguments separately. Admission validates metadata against that same assignment and includes it in duplicate-call checks. Session variable bindings resolve in the current activity context. Operator shares are relative to the registered project, only for narrowed Shell invocations. They inherit the primary workspace grant and write attenuation. Constrained project operations receive only their selected directory.

[MXC 1.2.0 filesystem policy](https://github.com/microsoft/mxc/blob/v1.2.0/docs/backends/bwrap/bubblewrap-backend.md#filesystem-policy) resolves Linux grants and maps them to bind mounts. An existing hard link or service socket inside a grant would remain visible. Offline registration checks these and nested mounts. The operator must keep mount topology and roots stable. Ordinary admission uses .NET directory component checks. The isolated entry point checks the resolved mounted paths and registered identities for fully mounted roots before dispatch. Delegated directories are path grants and have no registered inode identity. A directory scan cannot secure a concurrent namespace change. Do not use deployments where untrusted host processes can attach resources or replace grant roots.


### Windows qualification

Use a disposable [supported Windows 11 build](https://github.com/microsoft/mxc/blob/v1.2.0/docs/backends/process-container/os-version-support.md), a trusted Python 3.13 installation and the repository SDK. From PowerShell run

```powershell
$env:ORUX_PYTHON = (Get-Command python.exe).Source
dotnet restore Orux.slnx
dotnet build src/Orux.Service --no-restore
python -m pip install websocket-client==1.9.0
python tests/session_contexts.py
$env:ORUX_NATIVE_SHELL_TEST = "1"
dotnet test tests/Orux.Tests --no-restore --filter FullyQualifiedName~NativeShellTests --logger "console;verbosity=detailed"
```

The explicit test flag requires native containment. In discovery-only hosted runs, NO PROCESSCONTAINER means a discovery rejection only. Require successful PowerShell and Python execution, persistence, denied sibling reads and read-only writes, trusted imports and cancellation. Separately verify network denial against a controlled listener, junction and hard-link rejection, deadline and descendant settlement, and service termination with a pending side effect before declaring platform containment qualified. Windows Server checks are insufficient for that claim.
