[Documentation](README.md)

# Administer a Linux installation

Use [Get started with Orux](getting-started.md#install-on-linux) for the first installation. The server installer defaults to the AI profile. For a server that runs workflows without AI activities, pass `--profile core` to `install.sh`. Run the installer and commands on the server as its dedicated, non-root Linux account. The examples below use `orux` for the installed command. If your terminal cannot find it, use `"$HOME/.local/bin/orux"`.

Before upgrading a server with existing sessions, read the [database upgrade requirements](environments.md#upgrading). Earlier builds with different ledger owners require fresh state. Preserve the original state and workspaces.

## Linux sandbox packages

The installer checks for Bubblewrap, slirp4netns, util-linux, iproute, iptables, system CA certificates and Python 3.12 or later.
Interactive installation offers to install missing packages through APT or DNF.
Run the installer as your normal account. Only the package manager uses sudo.
The distribution manages updates to these shared packages. Uninstalling Orux leaves them in place.

For unattended installation, pass `--install-dependencies` with sudo access, or `--skip-dependencies` to manage packages yourself.
Without either flag, unattended installations report missing packages and continue.
Run `orux update --install-dependencies` to repeat setup, including on the current version.
The `--check` option never installs packages.

Use a distribution with a suitable system Python, such as Debian 13, Ubuntu 24.04 or Fedora 43.
The kernel and host security policy must permit unprivileged user and network namespaces.
The installer warns if the namespace check fails. It leaves AppArmor and kernel policies unchanged.
Package installation alone cannot override administrator restrictions.

## Run Orux as a background service

On Linux with a systemd user manager, the installer registers a user service. Stop any foreground copy with **Ctrl+C**, then run:

```bash
orux start
orux status
```

Expect **Ready**. Use `orux stop` to shut it down, `orux restart` to apply configuration changes and `orux logs --follow` to watch its logs. Run `orux enable` to start automatically when your account logs in and `orux disable` to undo that choice. On systems without a systemd user manager, keep `orux run` in a terminal or supervise that command using your deployment's service manager.

## Serve remote workstations

1. Install and start the server. By default it listens locally on port `7331`. Keep the database and the processes that write it on one host.
2. Provide a trusted HTTPS address through a secured gateway. Route the server's HTTPS and WebSocket traffic through it. Orux Web runs on each user's workstation and connects to the execution server. Keep the Orux Web listener local to that workstation.
3. Share the HTTPS address and the API token through a secure channel.
4. Verify the connection with **Connections → Test**. See [workstation setup](getting-started.md#connect-to-an-existing-server).

## Protect and replace the API token

Anyone with the operator token can change workflows, inspect sessions and approve requests.
Give it only to people and applications you trust with all these operations.
Use [scoped grants](grants.md) for integrations. Revoke them separately when you rotate the operator token.
An approval cannot prove that a different person reviewed the request.
Keep tokens out of URLs, logs, workflow inputs and execution environments.
Configure the TLS gateway to forward the Authorization header without logging it.

Setup generates a random token under `credentials` in `~/.config/orux/auth.json` with the key `server.token`.
Share only that value. The file can also contain provider credentials.
The server and Orux Web store credentials in plaintext. Protect backups.
Use mode 0700 for private directories and 0600 for credential files under the installation account.

To replace the token, stop the server. Replace only `server.token` with a new random value.
Use 32 random bytes encoded as 64 hexadecimal characters.
The environment variable `ORUX_TOKEN` overrides this value and supplies the token for a manually configured host.
Replace the effective value before you restart the server.
Local workstation discovery reads the file again on each connection.
For an environment override, enter the effective token manually.
For saved connections, use **Connections → Edit connection → Replacement API token**.
Replacing the token preserves the instance's sessions and execution records.

![Edit connection offers Test and a field for the replacement server token.](images/edit-connection.png)

Set `access.grants` in `config.toml` to limit resources for the whole instance.
For example, use `grants = ["provider/local"]` under `[access]`.
Omit the list for catalogue defaults. An empty list grants no resources.
See [tool and workspace permissions](tools.md).

## Configure providers and server settings

Use [Connect a model provider](first-ai-conversation.md#connect-a-model-provider) for first setup. Run `orux provider list` to see the connections and `orux provider test NAME` to check a named connection. A successful test verifies model discovery. A specific inference request also depends on the model, settings and account permissions.

Use `orux provider edit NAME` to change a connection and `orux auth login NAME` to store a key at the hidden prompt. For automation, `orux auth login NAME --stdin` reads the key from standard input. `orux auth logout NAME` removes the referenced key and can affect several connections when they share that reference. Replace `NAME` with your connection name in each command. Use a trusted HTTPS API base or a loopback HTTP endpoint. A root URL uses the provider's `/v1/` endpoint.

The installed AI server applies provider and key changes without a restart. Finish affected runs before changing an endpoint or credential reference. These changes invalidate the previous connection revision.

When Orux accepts a run, it records the permitted provider names and revisions, not keys. Child runs inherit this snapshot. Dynamic selection remains available, but existing runs cannot select providers added later.

To delete a connection, select **Delete NAME** under **Resources → Providers** on the local workstation. Alternatively, run `orux provider remove NAME --yes`. Both methods retain stored keys.

Open **Replace API key** to change a provider credential. Select **Save API key** to apply it.

![The local provider card separates key replacement from connection deletion.](images/manage-provider.png)

Orux blocks deletion if a published workflow names the provider directly. It also blocks deletion if any unfinished run includes the provider in its snapshot, even without using it. This includes queued, running and suspended runs. Change or unpublish affected workflows and finish or cancel affected runs first.

If a published workflow selects providers dynamically, check its possible inputs before confirming the warning. In the terminal, append `--allow-dynamic` to confirm. This option cannot override either block.

Use `orux config path` to find the settings file, `orux config reference` for the fields and defaults and `orux config show --effective` for resolved settings. Use `orux config edit` to make several changes or, for example, `orux config set server.port 7333` to set one field. Validate with `orux config validate` before restarting. Resolve an invalid edit with the private draft filename printed by the command and `orux config edit --resume FILENAME`.

## Update or uninstall

Check publication and read the notes of the version you intend to install. Before updating a shared instance, finish or account for pending work and take a consistent backup.

```bash
orux update --check
orux-web update --check
```

The first checks the server, the second checks the workstation. Run `orux update` on the server and `orux-web update` on the workstation to install the verified packages. Restart Orux Web after its update. The server installer checks the existing database pair and restarts an active managed service. A foreground server needs a manual restart.

If an update fails, inspect `orux doctor` and `orux logs` before retrying. A successful update retains the previous binaries. If recovery requires an earlier version, restore a compatible backup with the matching binaries and profile.

`orux uninstall` removes the server binaries and service registration. `orux-web uninstall` removes the workstation binaries. By default both keep their data. Stop the applications first. The `--purge` options ask for typed confirmation and delete server configuration, credentials and default data, or the workstation's saved connections and tokens, respectively. Custom server data directories need separate handling.

## Back up and restore

Stop the server and wait for it to exit. Copy the entire server data and configuration directories, including both databases, SQLite sidecar files, workflows, skills and workspaces. Include externally configured workflow, skill and contract directories. Preserve ownership and permissions. Then restart the original server.

| Default directory | Contents |
| --- | --- |
| `~/.config/orux` | Server configuration and credentials |
| `~/.local/share/orux` | Server data, including `orux.db` and `elsa.db` |
| `~/.config/orux-web` | Workstation connections and credentials |
| `~/.local/state/orux` | Server installation metadata |

The defaults follow the respective `XDG_CONFIG_HOME`, `XDG_DATA_HOME` and `XDG_STATE_HOME` settings. `ORUX_STATE` can override the server data directory. The server installer supports `ORUX_INSTALL_ROOT` and `ORUX_BIN_DIR` for custom binary locations. Reuse the same overrides for maintenance.

Restore into a separate private directory with compatible binaries, configuration and the matching database pair. Use isolated provider and tool endpoints during recovery checks if live calls would affect production. Check readiness, published workflows, recent executions and pending requests before putting the restore into use. For an interrupted external operation, verify its actual effect before retrying it.

## Migrate an existing manually configured installation

This procedure imports supported legacy settings and credentials. Check the state compatibility of the source installation first. The installer does not convert old EF databases or incompatible development state. Keep the original executable and paired databases for historical access.

1. Stop the writer and back up both databases, workflows, configuration and credentials. Install matching server binaries and profile. Keep data in the existing private directory by setting `ORUX_STATE`, or copy it to the new installation's data directory.
2. Prepare a private, mode-0600 file with literal assignments and the current `ORUX_TOKEN`. Combine split legacy settings into this file. Keep referenced files at their existing absolute paths. The importer rejects shell expansion, unknown fields and conflicting credentials.
3. Run the following as the installation account. Replace the example path with the full path to your private file. Review the imported configuration before starting the service.

   ```bash
   orux config migrate-env /absolute/path/to/private-environment
   orux config validate
   orux setup --non-interactive
   ```

4. Verify the installation and check existing pending interactions. Retain compatibility settings while sessions, suspended work or published definitions still depend on them. Publish a new workflow revision when switching to a named provider connection.

[Connection and execution troubleshooting](troubleshooting.md) · [Workflow data reference](typed-workflows.md)

## Capacity and execution limits

Use [capacity settings](capacity.md) to configure byte limits. Orux allows 12 provider calls per execution tree by default. It records usage without imposing cumulative token budgets. Set `limits.max_input_tokens` and `limits.max_output_tokens` to enforce budgets independently. Orux releases unused reservations after providers report usage. Provider discovery can supply a model context window. Review existing workflows before changing their provider settings.
