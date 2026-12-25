[Documentation](README.md)

# Sessions, Shell and Python

A session preserves interaction state across runs. Create it with **New Session** or call `session/start`. A preferred workflow is optional. Choose any authorised published workflow for each run. The run keeps the revision admitted at submission, including across a restart. A later submission picks up the current publication. Draft tests stay tied to their test draft. Omit `sessionId` for a standalone run.

![The first step of New Session selects an environment before any workflow.](images/choose-environment.png)

## Sharing state

Declare a session variable with the same name and schema in each participating workflow. Initial values apply only to missing variables. An explicit null remains a value. Run variables and previously evaluated outputs remain private to their invocation.

One root execution tree owns a session at a time. Other submissions wait automatically. At a quiet human interaction the tree can publish its root changes and release ownership. Resuming takes a fresh view. If a planner sets `Counter` to 5 before asking a question and an implementation workflow sets it to 10 while the planner waits, the planner reads 10 after resuming. An output that captured 5 still contains 5. Failure or cancellation discards unpublished root changes. Earlier publications survive.

A normal callable inherits an isolated view of its caller. Its successful changes become visible on return. Parallel branches also have isolated views. A successful Join publishes their changes together. Disjoint writes combine. Two independent writes to the same variable conflict even if the values match. No part of a conflicting batch is applied. A Race accepts only a successful winner. Unfinished branches stay private during suspension and can conflict with intervening changes. Active processes, pending deliveries and uncertain effects can keep checkout held.

A completed session run has published its eligible changes, including for an independently delegated child. Checkout can remain held briefly during worker cleanup. Wait for `checkout.held` to clear before shutting down for offline administration. An uncertain execution holds the session until reconciliation or [manual continuation](troubleshooting.md#continue-a-session-after-an-uncertain-execution). Cancelling a caller does not undo an independent child's completed publication.

Managed conversation checkpoints belong to the workflow, revision and activity. Use explicit values for intentional cross-workflow continuity. Custom activities retain their supplied Context.

## Delegating work

1. Select the [callable revision](workflow-invocation.md#select-the-child-revision) on the activity.
2. Expand its name below **Tools and callable revisions**.
3. Enable **Independent child session**.
4. Enter a stable **Child session name**.

![The child session settings show a fixed name and optional environment and directory.](images/child-settings.png)

The parent session owns that name. The child has its own persistent state. Use explicit inputs and outputs to communicate. Different names can run concurrently. An active child cannot be reused concurrently.

A callable row can specify the following property, keyed by its existing pinned binding.

```json
{
  "childSessions": {
    "workflow:developer@REVISION": {
      "name": "developer-a",
      "environment": "dev",
      "directory": "worktrees/feature-a",
      "readOnly": false
    }
  }
}
```

Use an existing directory relative to the selected registered project. Components use letters, digits, underscores and hyphens. Both workflows need the necessary grants. A narrower directory excludes the shared home.

For a direct call or an agent assignment, bind settings to declared session variables using `nameVariable`, `directoryVariable`, `environmentVariable` (strings) or `readOnlyVariable` (boolean). Alternatively, enable **Agent selects** for particular fields on a Managed Agent, Custom Agent or Intelligent Dispatch assignment. Each field has one source. A selectable or variable-bound environment requires a fixed list of permitted IDs in `environments`. A fixed read-only assignment cannot be widened.

When you enable **Agent selects environment**, enter the permitted names in **Permitted environment IDs (comma separated)**.

![The agent can select dev or staging for the reviewer session.](images/agent-selects.png)

For example, set the assignment to `{"environment":"dev","select":["name","directory","readOnly"]}`. The function declaration then expects the ordinary application arguments inside `arguments`, alongside the selected fields. A call might look like this.

```json
{
  "arguments": {"input": "Implement the parser and report the commit ID"},
  "name": "parser",
  "directory": "worktrees/parser",
  "readOnly": false
}
```

Only the inner arguments reach the callable input contract. With no selectable settings, the ordinary function signature stays unchanged. Session and environment administration remain outside Shell and Python.

The first invocation creates the named session. Reuse requires matching configuration. Use `session/children` with the parent session ID to inspect ownership and `session/close-child` with the parent ID and name to retire an idle child. Close descendants first. Closed names cannot be reopened. Closing preserves files and environment registrations.

## Prepare a computational environment

Shell and [specific executable tools](tools.md#register-a-specific-executable) use MXC.
Linux administrators can repeat `--programs=/absolute/path` during environment registration or updates.
These read-only directories apply to every process in the environment, including delegated calls.
They grant no tool permissions.

Computational tools are optional. Linux requires an unprivileged account, user namespaces, the MXC Bubblewrap backend, Bash and system Python 3.12 or later. Use an ordinary local directory for the persistent home and optionally another for the workspace. Keep them separate from application state, configuration, credentials and installed code. Use trusted system runtime directories. Avoid symlinked roots, nested mounts, hard links, special files and Windows reparse points. Keep roots and their ancestors stable while serving. Registration checks existing hard links, special files and nested mounts. Commands do not rescan the tree. Never introduce host sockets, external hard links or mounts into a live grant. Use a dedicated project directory controlled by trusted users.

Windows uses native MXC ProcessContainer with PowerShell and an administrator-selected absolute `ORUX_PYTHON` interpreter path. Windows Server qualification covers workflows and backend unavailability. Native Windows containment remains unqualified. See [Microsoft's supported builds](https://github.com/microsoft/mxc/blob/main/docs/backends/process-container/os-version-support.md). There is no WSL, Docker or unrestricted execution fallback.

### Add an environment in the web client

1. Select **Use local workstation**.
2. Open **Resources → Environments**.
3. Select **Add environment**.
4. Enter a unique name such as `project`.
5. Enter the absolute path to an existing private home directory.
6. Select a registered project and access level if necessary.
7. For outbound connections, select **Allow outbound network access** on Linux.
8. For trusted projects, optionally select **Inherit project instructions and skills**.
9. Optionally select **Inherit GitHub CLI authentication** for trusted Shell workflows.
10. Select **Add environment**.

![The Add environment form shows optional access settings disabled by default.](images/environment.png)

Orux disables project guidance by default. The command-line flag is `--inherit-guidance` for environment registration or update.
Managed Agent reads `AGENTS.md` and discovers `.agents/skills/**/SKILL.md` in the effective working directory.
This directory is the project, the delegated subdirectory or the private home.
Orux does not search above that directory.
A project author can influence model behaviour through these files. Enable inheritance only when you trust the files.
The setting grants no extra tool permissions. Explicit file loaders work independently of automatic inheritance.

The running server loads the new environment on the next request.
Open **Sessions → New Session**. Choose the new name in step one.

![The first step lists the new project environment.](images/project-session.png)

Keep the same environment when you change workflows in this session.
To check your selection, open the gear beside **Switch session**.

![Session settings confirms that this session uses project.](images/project-settings.png)

Assign [tools to activities](tools.md#add-the-tool-to-a-workflow) once.
You can run the same workflow in sessions with different environments.

The web form grants access to the new environment under the default policy.
The form leaves tool grants unchanged.
An explicit `access.grants` list takes precedence over the default policy.
The form cannot change that list or grant project access.
Remote connections cannot register directories.

### Use the server account’s GitHub login

Orux disables this Linux option by default. Use it only when you trust every workflow with Shell access in this environment.
**Every Shell command can read and transmit the token.** The token carries the permissions of the server account’s active GitHub login.
Read-only project access does not restrict writes on GitHub.

1. Install GitHub CLI on the server. The sandbox must have access to `/usr/bin/gh`.
2. Run `gh auth login --hostname github.com` as the Orux service account.
3. In [Add environment](#add-an-environment-in-the-web-client), select **Allow outbound network access** and **Inherit GitHub CLI authentication**.
4. Assign [Shell](tools.md#add-the-tool-to-a-workflow) to the agent.
5. Start a session in the new environment. Ask the agent to run `gh api user --jq .login` to verify the account.

![The two checked options give Shell network access and the service account’s GitHub login.](images/environment-github.png)

For command-line registration or updates, include both `--allow-network` and `--inherit-github-auth`.
The setting grants no Shell access by itself.
To disable inheritance, [update the environment](#register-an-environment-at-the-command-line) without `--inherit-github-auth`.

Orux reads the current github.com login before each Shell command.
Switching the active GitHub CLI account changes the identity for the next command.
Orux supplies a sensitive `GH_TOKEN` to Shell. This overrides any environment variable with that name for Shell only.
Registered executables keep their configured variables. Orux does not save the inherited token in its environment files.

If you see `github_auth_unavailable`, Orux could not read the token and did not start the command.
Check that the service account can run `gh auth status --hostname github.com` and access its keyring.
Orux does not use `GH_TOKEN` or `GITHUB_TOKEN` from the server process for this lookup.

### Set environment variables

Shell and registered executables receive the current variables when each command starts.
Changes apply to existing sessions without a server restart.
Running commands keep their original values.

**Every workflow that can run commands in this environment can read these values.**
Use a separate environment if workflows need different credentials.

1. On the local workstation, open **Resources → Environments**.
2. Expand **Environment variables** on the environment card.
3. Enter a name and value. The editor accepts multiple lines. Select **Show value** to check the text.
4. Select **Sensitive** for credentials.
5. Select **Add or replace variable**.

![The dev environment shows a sensitive RELYX_API_KEY and the form for adding RELYX_URL.](images/environment-variables.png)

To replace a value, enter the same name and select the appropriate masking setting again.
Select **Remove** beside a name to delete it.
Orux shows the names and masking settings only.

Names can contain uppercase letters, digits and underscores. The first character cannot be a digit.
Orux reserves runtime settings such as `HOME`, `PATH`, `PYTHONPATH` and `ORUX_RUNTIME`.
Each environment can store up to 16 KiB of variable data, including JSON formatting.

The command line reads values from standard input. Use `printf` to avoid a trailing newline.

```sh
printf %s 'https://relyx.example.com' | orux environment set dev RELYX_URL
printf %s "$RELYX_API_KEY" | orux environment set dev RELYX_API_KEY --sensitive
orux environment list
orux environment unset dev RELYX_API_KEY
```

Orux stores values in plaintext in private files under the server state directory.
Protect these files and their backups.
**Sensitive** masks exact matches in command output, including Shell previews.
If a number or Boolean contains a sensitive value, Orux masks the whole field.
The tool fails if the masked field violates its output contract.
Commands can still copy, transform or transmit values. Keep credentials out of prompts and command text.

### Register an environment at the command line

Run the commands as the service account.
Drain active work before workspace registration, environment updates or retirement.
Stop the service for these operations.
You can register additional environments while the service runs.

For example, on Linux use

```sh
orux workspace register code /srv/projects/product
orux environment register dev /srv/agent-home code write
orux environment list
```

Choose `read` for inspection or omit both trailing arguments to work in the private home only. Use `environment update` with the same arguments to change policy or `environment retire dev` to remove the registration. A changed revision requires a new session. The older `workspace create NAME` provides managed storage for constrained tools.

Grant `environment/dev`, `workspace/code` and `tool/shell`. Direct writes also require `workspace-write/code`.
Restart the service after workspace registration or configuration changes.

With the default policy, add `--grant-environment` to grant access to the environment alone.
Use `--grant-shell` to grant both environment and Shell access.
Repeat the desired flag on updates. Without either flag, the registration supplies no grants.

Select the environment when creating a session. Assign **shell** alone to a general-purpose Agent, or use Tool Call directly. Enable `shell_approval = true` under `[modules.local_tools]` for per-invocation approval. A reviewer can instead receive only `workspace_read` and `workspace_search`.

### Allow outbound connections on Linux

Orux blocks external connections by default. The [server installer](administration.md#linux-sandbox-packages) checks the Linux sandbox requirements.
Use the checkbox during local registration or include `--allow-network` on the command line.

```sh
orux environment register online /srv/online-home --grant-shell --allow-network
```

This setting allows Shell and registered executables to connect to any reachable destination, including local network services.
Commands can transmit anything they can read. Grant access only to trusted workflows.
The setting does not grant Shell access or publish listening ports.
Direct workspace tools remain offline.

MXC manages DNS inside the private network. When the host uses only loopback resolvers
and at least one uses IPv4, MXC directs queries through the slirp4netns forwarder.
Leave the host DNS settings unchanged. Keep TLS verification enabled.

Online tools can read system configuration under `/etc`, including the system CA certificates.
Orux masks standard account files, SSH configuration, and common private key and credential directories.
Keep custom secrets outside world-readable system configuration.
MXC excludes host resolver sockets and the Docker socket from its default mounts.

To disable networking, stop the server and update the environment without `--allow-network`.
Repeat the other grants and options you want to keep.

```sh
orux environment update online /srv/online-home --grant-shell
```

Restart the server and create a new session after an update.
Check `allowNetwork` in `orux environment list` or inspect `orux.runtime()["network"]` inside the environment.

## Worktrees and shared directories

Suppose the registered project contains a repository in `source`, a sibling `reference` dataset and a directory for worktrees. Let the coordinator use the full project. For Shell in delegated subdirectories, explicitly share the common metadata and dataset.

```sh
orux environment register dev /srv/agent-home code write --share-write=source/.git --share-read=reference --timeout=90
```

These options accept up to 16 relative directories under the same registered workspace. They apply to **every narrowed Shell assignment** in this environment. Shared directories must exist at launch and be separate from the delegated working directory. Do not use them to restrict a parent that already has the whole project. Read-only delegation downgrades all writable shares. Without a share, Git cannot use metadata outside its worktree.

Use the [coordinator example](../examples/tool-platform/workflows/coordinator.json). Publish [shell-agent](../examples/tool-platform/workflows/shell-agent.json) with grants for `model/default`, `tool/shell`, `environment/dev`, `workspace/code` and `workspace-write/code`. Replace both `REVISION` placeholders with its published basis. Grant the coordinator those resources and `workflow/shell-agent`. Start a session on `dev`. Try the following instruction.

> Inspect source and split the task into at most two changes. Use git -C source worktree add -b parser ../worktrees/parser and a separate branch for tests. Delegate each to the same developer function with distinct names and directories. Ask for commit IDs and test results. Use a third read-only session to review. Return corrections to the original developer using the same name and directory.

The worktree and writable common Git directory allow staging and commits without exposing the other checkout's working files. Shared Git objects, refs, configuration and hooks are sensitive. A writer can affect other branches and future commands, including commands run by the parent. Use mutually trusted writers. A reviewer who can read Git metadata can read repository history. Coordinate concurrent edits yourself.

## Running commands

Send `{"command":"python -m orux --help"}`. Shell starts in the project, or the private home without a project. On Linux, a single command can run a program such as

```bash
python - <<'PY'
import orux
from orux.filesystem import read_file, search_files
print(orux.runtime()["workingDirectory"])
print(sum("TODO" in read_file(name) for name in search_files("*.py")))
PY
```

`patch_file` requires one exact nonempty match, including overlapping occurrences.
It validates the original contents before atomic replacement.
Another writer can change the file between validation and replacement.
Consumers coordinate concurrent edits.

`search_text` skips binary files. It continues past unreadable files and files above 1 MiB or the remaining budget.
It raises `SearchIncomplete` after partial results, including traversal or match overflow.
Iterate inside a try block to keep earlier matches.
Unreadable subdirectories produce a warning by default. Use `strict=True` to include them in incomplete results.
The workspace search tool reports partial results with `truncated=true`.

Use `orux.runtime()` for the effective platform, shell, workspace, home, access, advisory modification flag and assigned callable descriptions. The snapshot grants no authority. Invoke workflows through the model's assigned functions or native activities. Direct project tools use the same Python functions with a fixed isolated entry point. Shell can also use ordinary programs and Python's standard library.

Each command gets a fresh process tree. Shell defaults to 30 seconds. Operators can set `--timeout=1` through `--timeout=600` in seconds at environment registration or update. The runtime snapshot includes `timeoutSeconds` and the effective `shared` locations. Workflow deadlines still apply. Output contains `exitCode`, `stdout`, `stderr`, `durationMs`, `truncated` and a nullable `artifact`. Nonzero command exits are data. Above 1,024 combined characters the artifact retains the full result. Exceeding 32 KiB on either stream stops the command. Treat artifacts and evidence as sensitive.

## Security and concurrency

Use trusted development deployments. Arbitrary Shell commands can change any writable content within their mounts. External networking requires explicit permission. Linux shares the host kernel. There are no aggregate CPU, memory, task or storage quotas. Commands can exhaust host resources. This deployment is unsuitable for hostile multi-tenant workloads.

Different sessions can edit the same files concurrently. Coordinate changes yourself. Environment files persist across commands, sessions and restarts. Never put secrets there. Inspect `run/get` for `checkout.held`, `waiting`, generations and `potentiallyModified`. Generations indicate possible intervening use by Orux. They cannot detect every host edit. Interrupted operations with uncertain effects are never automatically replayed.

## Upgrading

A server with a single API token cannot merge state from earlier builds with multiple owners.
Different owners can reuse the same submission key. The host rejects a ledger with another owner before dispatch.
Resolve pending work on the previous installation. Archive the paired databases and configuration for historical access.
Start with fresh state and configure a single list of [resource grants](administration.md#protect-and-replace-the-api-token).

For compatible installations, keep the database and registrations. Drain active work before upgrading the runtime. Review and republish definitions pinned to changed computational tool revisions. New sharing settings require an updated environment and a new session. Existing child names cannot be rebound.

For older workflow-pinned sessions, drain existing sessions and resolve uncertain effects on the old server. Archive the state directory and back up workspaces separately. A database containing workflow-pinned sessions requires a fresh state directory because private per-workflow values cannot safely be combined by name. No data is automatically deleted. Register existing directories again. Replace old Bash assignments and grants with Shell, rename the approval setting, and review and republish affected workflows. See [removed command and package capabilities](tools.md#govern-executable-operations).

## Offline builds

Provide a trusted SDK inside the approved runtime or project. Do not mount the host user's package or credential directories. For a self-contained .NET SDK project using only installed reference packs, put `<configuration><packageSources><clear /></packageSources></configuration>` in a project-local `NuGet.Config`. On Linux this setup avoids relying on host NuGet discovery.

```sh
mkdir -p "$HOME/.nuget/NuGet" "$HOME/scratch" "$HOME/packages"
export NUGET_SCRATCH="$HOME/scratch" NUGET_PACKAGES="$HOME/packages" DOTNET_CLI_HOME="$HOME"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true
dotnet build hello.csproj -p:RestoreConfigFile="$PWD/NuGet.Config" -p:NuGetAudit=false -p:UseSharedCompilation=false -nr:false
```

This offline example disables NuGet auditing for the build. Check dependencies separately. A longer deadline alone may not help when the SDK expects unavailable configuration or package sources.
