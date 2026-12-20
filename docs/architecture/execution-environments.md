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

Orux admits child workflows through `IWorkflowInvocations.BeginCalls`. Elsa schedules and resumes each instance.
A new root submission cannot preserve the parent’s authority, accounting or cancellation chain.
The runtime snapshot describes available callable contracts. It provides no submission channel.

`GovernedTool` checks inputs, resource grants and approvals. It records call admission and validates results.
`ShellTool` selects Bash or PowerShell and builds an argument vector.
Only Shell interprets caller input as command text.
`ExecutableDefinition` binds one typed input per dynamic argument. `ExecutableTool` sends both command forms through the same MXC dispatch.

[Brain profiles](../environments.md#brain-execution-profiles) use a separate command binding.
The session pins the execution profile and its revision.
A missing environment grants no command access.
Only a trusted operator activation can obtain the command bridge.
The command client uses a per-command Unix socket instead of an operator credential.
MXC handles Sandbox sessions. The Host backend starts a fixed launcher under the configured Linux account.
Both paths retain the governed Shell operation and process receipt.

The local administrator serializes environment registrations and replaces the registry file atomically.
HTTP requests and WebSocket messages trigger a check for new entries.
Orux publishes the environment resources and tool implementations together.
The server retains its previous catalog if validation fails.
Changes to existing registrations and their removal still require an offline server.

The local administrator can change [environment variables](../environments.md#set-environment-variables) while the server runs.
Orux stores them separately from the registry and reads them at each executable launch.
Changes do not alter the environment revision or invalidate pending approvals.
The launcher supplies values only to Shell and registered executables, including delegated commands in that environment.
The runtime snapshot excludes these values.
Orux masks sensitive output per invocation before it records results or stores output artifacts.

For [GitHub authentication](../environments.md#use-the-server-accounts-github-login), the host runs only `gh auth token --hostname github.com`.
The service account must use a trusted search path for this lookup.
After authorization, the reader has five seconds to retrieve a token before Shell starts.
Failure stops dispatch. Orux discards diagnostics from the host CLI.
Only Shell receives the inherited token through per-command sensitive variable handling.
The sandbox receives no access to the host keyring.

SQLite records the execution resource keys with each catalog change.
After a restart, Orux reconstructs the previous policy fingerprint with the current resource revisions.
Only matching policies can advance after an addition.
This preserves pending approvals without accepting changed resource revisions.

Admission identifies process tools by their environment requirement. Each tool needs its own explicit grant.
A project tool selects a fixed Python operation with typed input.
Project access requires the selected workspace and grants no private home or shared directories.

`MxcProvider.Dispatch` checks the runtime revision and resolves authority before recording durable intent.
It reserves the write budget for project mutations and records confirmed process results for both paths.
The provider accepts no caller-supplied mount policy. It checks the registered environment against the ledger selection.
A delegated directory excludes persistent home storage. Read-only delegation also attenuates shared mounts.
The execution path uses a concrete provider because both tool families require the same containment guarantees.

`MxcRuntime` probes the isolated interpreter and builds the MXC policy.
Linux uses the SDK Bubblewrap backend. Windows requests ProcessContainer.
Failed discovery or a failed isolation probe withholds dependent tools.
MXC starts the fixed library entry point with isolated Python startup.
It checks mounted identities before dispatch. The launcher accepts structured input and constructs a minimal environment.
It omits host credentials unless the administrator enables GitHub CLI authentication for Shell.
The environment revision controls outbound network access for Shell and registered executables.
Linux uses MXC egress with slirp4netns when the administrator enables access.
MXC owns the online resolver file and its symlink chain. An explicit file grant disables loopback DNS forwarding.
Online tools use the MXC baseline with additional masks for account and credential paths.
Offline tools retain the broader system directory masks.
Ingress and host loopback remain disabled. Workspace operations and the interpreter probe remain offline.

Shell can run any accessible code, including a copied CLI. Orux cannot infer intent from a command name.
Keep tokens, forwarding services and management sockets outside every grant.
A host process can invalidate registration checks by changing filesystem topology.
Trusted extensions share host privileges. Static checks cannot constrain arbitrary binaries.

`MxcExecution` owns spawn, bounded stream reads, deadlines and cancellation.
It starts the deadline before spawn. Cancellation, deadline or overflow requests termination.
Only confirmed exit and stream closure establish settlement.
The supervisor allows five seconds for cleanup. An expired wait leaves intent open, including direct project reads.
The SDK task retains its resources until cleanup ends. A stalled native call can outlive its caller.
Recovery never replays uncertain operations.

Linux [tool administration](../tools.md#register-a-specific-executable) updates `executable-tools.json` under the offline writer lock.
It checks for outstanding work and atomically replaces the private file.
Only environment registration and updates can add read-only program directories. The launcher verifies their mounted identities.
The host opens the executable with O_PATH and checks its type before reading the same inode.
The revision includes the resolved path, binary digest, runtime and full definition, including any output schema.
The launcher checks the mounted path and digest against that pin. It requires a read-only mount.
MXC determines which system paths and dependencies the process can see.
The host hashes the executable again before recording intent. Trusted administrators must prevent replacement between inspection and launch.
The launcher executes the verified canonical path and preserves the requested program name in argv.
Scripts can depend on their filename. Executing a descriptor would change that path and interpreter behaviour.
The host must keep installed code stable through exec.
A per-request marker distinguishes a failed launch from a program that returns the same exit code.
Tool registration adds no executable mount. The program must already exist inside the MXC view.
The provider settles the process before `ExecutableTool` interprets the result.
Structured calls require zero exit and valid UTF-8. `GovernedTool` checks complete JSON, capacity, schema and protected values.
Process mode retains previews and optional artefacts.
Review each option grammar. Only administrator-approved values can precede a fixed option terminator.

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

The pinned assignment determines the selectable metadata. Model schemas nest the projected application arguments separately. Admission validates metadata against that same assignment and includes it in duplicate-call checks. Session variable bindings resolve in the current activity context. Configured shares are relative to the registered project, only for narrowed Shell invocations. They inherit the primary workspace grant and write attenuation. Constrained project operations receive only their selected directory.

[MXC 1.2.0 filesystem policy](https://github.com/microsoft/mxc/blob/v1.2.0/docs/backends/bwrap/bubblewrap-backend.md#filesystem-policy) resolves Linux grants and maps them to bind mounts. An existing hard link or service socket inside a grant would remain visible. Offline registration checks these and nested mounts. The administrator must keep mount topology and roots stable. Ordinary admission uses .NET directory component checks. The isolated entry point checks the resolved mounted paths and registered identities for fully mounted roots before dispatch. Delegated directories are path grants and have no registered inode identity. A directory scan cannot secure a concurrent namespace change. Do not use deployments where untrusted host processes can attach resources or replace grant roots.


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
