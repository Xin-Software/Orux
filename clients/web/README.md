# Orux Web development

For installation, connecting to a server and first use, see [Get started with Orux](../../docs/getting-started.md). For the interactive development loop, see [Web UI development with Air](../../docs/development.md#web-ui-development-with-air).

<a id="install-and-open"></a>
<a id="connect-to-a-server"></a>
<a id="build-your-first-workflow"></a>
<a id="sessions-and-inference"></a>
<a id="callable-workflows"></a>
<a id="watch-and-respond"></a>
<a id="create-a-tool"></a>

For user guides, see [Connect to Orux and run your first workflow](../../docs/getting-started.md), [Build and edit workflows](../../docs/workflows.md), [Create an assistant](../../docs/first-ai-conversation.md), [Reuse a workflow](../../docs/workflow-invocation.md), [Work with sessions and requests](../../docs/operations.md) or [Give a workflow a tool](../../docs/tools.md).

Use [Default or Advanced mode](../../docs/workflows.md#connect-activities-and-pass-information) to inspect workflow connections.
[Register an environment](../../docs/environments.md#add-an-environment-in-the-web-client) locally. Select it when you create a session.

![The session wizard selects an environment before the first workflow.](../../docs/images/choose-environment.png)

## Independent build and qualification

From this directory:

```bash
go mod verify
go test ./...
go build -trimpath -o orux-web .
./orux-web --no-browser
```

The Go module builds without the server source, a .NET SDK, Python or Node. Its binary embeds all templates and browser assets. Go module versions and hashes are recorded in `go.mod` and `go.sum`. Vendored browser dependencies are HTMX 2.0.11, Bulma 1.0.4, Drawflow 0.0.60 and selected Lucide icons. The client embeds IBM Plex Sans and IBM Plex Mono (Fontsource 5.3.2 for Mono). Their notices are in `static/vendor`. The release packager includes notices for the Go runtime and linked modules.

`release/package.sh VERSION ABSOLUTE_OUTPUT_DIR` builds a standalone Linux archive and installer. Run `tests/install.sh ABSOLUTE_OUTPUT_DIR VERSION` for a temporary installation, recovery and update test. `node --test tests/graph.test.mjs` checks the document adapter. Browser qualification takes independent executables:

```bash
go build -o /tmp/orux-web-gateway ./tests/tlsgateway
uv run --with playwright==1.59.0 playwright install chromium
uv run --script tests/browser.py ./orux-web /path/to/Orux.AI --tls-gateway /tmp/orux-web-gateway
uv run --script tests/providers_browser.py ./orux-web /path/to/Orux.AI
```

A native browser installation can be selected with `--chromium /path/to/chrome`. The browser test creates disposable state, uses a local inference fixture, and stops only the processes it starts. Run with the module qualification host and `--module` to check third-party activity controls. Browser tooling and the test TLS gateway are development dependencies.

## Configuration and security

**Resources → Providers** uses the local account's `~/.local/bin/orux` administration commands for **Use local workstation** connections.
Set `ORUX_BIN_DIR` to the absolute installation directory for a custom CLI location.
The development launcher sets `ORUX_WEB_LOCAL_SERVER` to the absolute path of its trusted server executable instead.
The web backend sends API keys through standard input. Only the server credential store persists them.
Remote profiles cannot administer providers.
Provider creation and credential storage use separate commands. Avoid concurrent CLI edits to the same connection during setup.

Orux Web uses `$XDG_CONFIG_HOME/orux-web` (default `~/.config/orux-web`). Its TOML configuration contains the selected connection, display names, endpoints, credential references and the application preferences:

```toml
schema_version = 1

[application]
port = 7332
open_browser = true
```

Use the connection form to maintain named profiles. The credential store is **plaintext protected by filesystem permissions**. The private directory requires mode 0700. Files require mode 0600 and a single link, owned by the current user. Writes use atomic replacement. One process holds the profile directory lock. Protect your account and its backups. Browser-side storage holds canvas coordinates. API tokens stay in the Go backend after entry. Provider secrets remain on the execution server.

The local browser and other programs running under the same workstation account are trusted. The HTTP listener binds to IPv4 loopback and validates Host, Origin, a private launch session and mutation CSRF tokens. Use the browser locally. Exposing this listener through a public reverse proxy or a shared host requires a separate security design. Serve the **execution server** over TLS when connecting remotely.

Orux Web negotiates Orux protocol 1 and requires sessions and execution-records. Workflow editing requires authoring capability. The pinned graph requires execution-topology. Native workflows without a graphical projection remain inspectable through structured records.

