[Documentation](README.md)

# Administer a Linux installation

Use [Get started with Orux](getting-started.md#install-on-linux) for the first installation. The server installer defaults to the AI profile. For a server that runs workflows without AI activities, pass `--profile core` to `install.sh`. Run the installer and commands on the server as its dedicated, non-root Linux account. The examples below use `orux` for the installed command. If your terminal cannot find it, use `"$HOME/.local/bin/orux"`.

Before upgrading a server with existing sessions, read the [database upgrade requirements](environments.md#upgrading). Schema 8 requires fresh state for servers with workflow-pinned sessions. Preserve the original state and workspaces.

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
3. Share the HTTPS address and the runner token from the server's private `runner.token` file through a secure channel. Issue operator access only to people who should edit workflows or make privileged decisions. With default setup, both credentials are in the `credentials` object of `auth.json` as `server.runner` and `server.operator`. Distribute the appropriate individual credential and protect the complete file.
4. Verify that the workstation can use **Connections → Test** with its runner access. If it needs authoring, check operator access separately. [Workstation connection instructions](getting-started.md#connect-to-an-existing-server).

Runner and operator permissions are separate. Configure `access.runner_grants` and `access.operator_grants` with the exact resource keys each role needs, for example `provider/local`. An omitted list permits that role's available catalogue. An empty list grants no resources. Use separate Linux accounts for people who should have runner authority only. Use [tool and workspace permissions](tools.md) for operations that access files or run programs.

The credential files store plaintext protected by filesystem permissions. Keep private directories at mode 0700 and credential files at 0600, owned by the installation account. Protect configuration and backups as you would the live credentials. Orux Web also stores saved runner tokens locally. Remote operator access is cleared when you lock it, switch workspaces or exit Orux Web.

## Configure providers and server settings

Use [Connect a model provider](first-ai-conversation.md#connect-a-model-provider) for first setup. Run `orux provider list` to see the connections and `orux provider test NAME` to check a named connection. A successful test verifies model discovery. A specific inference request also depends on the model, settings and account permissions.

Use `orux provider edit NAME` to change a connection and `orux auth login NAME` to store a key at the hidden prompt. For automation, `orux auth login NAME --stdin` reads the key from standard input. `orux auth logout NAME` removes the referenced key and can affect several connections when they share that reference. Replace `NAME` with your connection name in each command. Use a trusted HTTPS API base or a loopback HTTP endpoint. A root URL uses the provider's `/v1/` endpoint. Restart after credential or configuration changes. Drain affected active and suspended work before changing the resource catalogue, endpoint or credential reference. Existing sessions can depend on the earlier connection revision.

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
2. Prepare a private, mode-0600 file with literal assignments and both original server tokens. Combine split legacy settings into this file. Keep referenced files at their existing absolute paths. The importer rejects shell expansion, unknown fields and conflicting credentials.
3. Run the following as the installation account. Replace the example path with the full path to your private file. Review the imported configuration before starting the service.

   ```bash
   orux config migrate-env /absolute/path/to/private-environment
   orux config validate
   orux setup --non-interactive
   ```

4. Verify the installation and check existing pending interactions. Retain compatibility settings while sessions, suspended work or published definitions still depend on them. Publish a new workflow revision when switching to a named provider connection.

[Connection and execution troubleshooting](troubleshooting.md) · [Workflow data reference](typed-workflows.md)

## Capacity and execution limits

Use [capacity settings](capacity.md) to configure byte limits. The default execution budget allows 12 calls, 65,536 input tokens and 4,096 output tokens. Orux releases unused reservations after providers report usage. Provider discovery can supply a model context window. Review existing workflows before changing their provider settings.
