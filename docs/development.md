[Documentation](README.md)

# Develop Orux

See [Contributing](../CONTRIBUTING.md) for repository conventions and [engineering architecture](architecture.md) for implementation boundaries.

## Run the qualification suite

Install the exact Linux SDK in `global.json` and Python 3.12. From a clean checkout:

```sh
python3 -m venv .venv
. .venv/bin/activate
python -m pip install websocket-client==1.9.0
./scripts/qualify.sh
```

CI runs the same script. It restores centrally pinned packages, builds Debug and Release, runs the .NET tests, qualifies Elsa persistence across three processes and exercises Microsoft Agent Framework with an offline provider. It then exercises both service profiles, workflow invocation and authoring, independent module activities and provider sessions, checks formatting and assembles the archives. Set `ORUX_NATIVE_SHELL_TEST=1` to require MXC execution on Linux. Run `bash .github/scripts/qualify-environments.sh` for isolation and recovery checks.
The ModuleAuthoring qualification host supplies compiled test tools when `ORUX_TEST_TOOLS=1`.
Use its binary for `scripts/measure-types.py`. Production hosts do not include these fixtures.

Production code lives in `src/`, clients in `clients/`, application tests in `tests/` and independent framework and module probes in `tests/qualification/`. Both release hosts cross-publish for Linux x64 and ARM64. Service tests execute the binary matching the local architecture.

## NuGet dependencies

Pin each direct dependency once in [Directory.Packages.props](../Directory.Packages.props).
Use an exact version such as `[1.2.3]`. Add a versionless `PackageReference` to each project
that needs the dependency. Avoid project-specific versions.

Let NuGet resolve transitive dependencies. If projects resolve different versions of a package,
review their requirements and select one compatible version in the central file.
Remove alignment pins when all projects agree without them.
Run `python3 scripts/lint.py` to verify the resolved versions across all projects.
Central version pins do not record package content hashes.

## Release archives

Build self-contained release packages from the repository root. This path is for developers and administrators who need packages before public downloads are available. Install the SDK pinned in [global.json](../global.json), Go as specified by [go.mod](../clients/web/go.mod), and the installer utilities listed in [Get started](getting-started.md#install-on-linux).

```bash
dotnet restore Orux.slnx
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Directory.Build.props)
./scripts/package-release.sh
clients/web/release/package.sh "$version" "$PWD/artifacts/v$version"
./scripts/release-checksums.sh "$PWD/artifacts/v$version"
(cd "artifacts/v$version" && sha256sum -c SHA256SUMS)
```

The two server profiles are built for Linux x64 and ARM64. The web package matches the build machine's Linux architecture. The archive directory contains the installers, packages and combined checksum manifest.

To exercise both installers from these local packages, run the following from the same checkout and terminal. Use a disposable Linux account or VM to keep this installation separate from any existing Orux data. The installers create the same per-account installation as the public release path.

```bash
mirror=$(mktemp -d)
mkdir -p "$mirror/download"
ln -s "$PWD/artifacts/v$version" "$mirror/download/v$version"
ORUX_RELEASE_BASE="file://$mirror" bash "artifacts/v$version/install.sh" --version "v$version"
ORUX_RELEASE_BASE="file://$mirror" bash "artifacts/v$version/install-web.sh" --version "v$version"
```

Continue from server setup in [Get started](getting-started.md#install-on-linux). See the [web client development guide](../clients/web/README.md) for a standalone build and browser checks.

## Web UI development with Air

Install Go (at least the version in `clients/web/go.mod`) and Air. The maintained configuration is qualified with Air 1.67.5:

```sh
go install github.com/air-verse/air@v1.67.5
export PATH="$(go env GOPATH)/bin:$PATH"
cd clients/web
air
```

Open the **private launch link printed by Orux Web** in your local browser, or paste it into VS Code's shared browser and share that page with the coding agent. Authenticate once; keep Air running. Go, HTML, CSS, JavaScript (including `.mjs`), JSON and SVG edits trigger a debounced rebuild and restart, then an automatic full-page reload. Unsaved UI edits may be lost on reload. Build failures stop the old binary; fix the error to resume. Ctrl+C stops Air and removes its temporary build directory.

Air's built-in proxy is intentionally disabled: in 1.67.5 it listens on all interfaces, adds wildcard CORS and injects inline JavaScript incompatible with Orux's CSP. Its [proxy implementation](https://github.com/air-verse/air/blob/v1.67.5/runner/proxy.go) also rewrites upstream Host to `localhost:7332` while preserving the browser's Origin (`http://127.0.0.1:8090`); both conflict with Orux's exact boundary checks. Instead, Orux uses a small authenticated same-origin EventSource to detect process restarts. Use `http://127.0.0.1:7332`, **not port 8090**. No proxy, forwarded-header trust, extra origin or CSP exception is needed. Do not enable Air's proxy or expose the listener through a public tunnel.

Without Air, run `go run . --dev --no-browser --port 7332`. Development mode is opt-in and clearly announced at startup. Its random secret lives in `$XDG_CONFIG_HOME/orux-web/development/secret` (default `~/.config/orux-web/development/secret`), under a 0700 directory with a 0600 single-link file owned by your account. Only the browser session and CSRF state persist; launch tickets remain fresh and single-use. Production browser authentication never reads this secret. Saved server connections retain their existing behavior; operator access must still be unlocked after a restart.

To reset development authentication, stop Air, run this from `clients/web`, then start Air again and open its new private link:

```sh
go run . --dev --reset-dev-auth
air
```

Troubleshooting:

- **Port in use / another web client using this configuration:** stop the other instance. To use another port, change `--port` in `.air.toml` and open the newly printed link; the reload stream uses that same origin. To isolate saved connections as well, start Air with a separate `XDG_CONFIG_HOME`.
- **Private-link prompt:** open the latest launch link, not a previously consumed ticket. Use the exact printed `127.0.0.1` address, not `localhost`. After resetting authentication or switching to production mode, authenticate again.
- **Unsafe/corrupt development state:** startup fails closed, including reset. Stop Air, inspect the printed state path, ownership and permissions. For corrupt state, remove only that development `secret` file after confirming it is your regular, single-link file; do not remove server credentials or weaken their permissions.
- **No reload:** confirm `DEVELOPMENT MODE` appears, the build succeeded, and the shared page is still open at the printed origin. Reopen the current private link if the browser session was cleared. Normal production launches intentionally have no reload stream.

Qualification from `clients/web`: run `go test ./...`, then `uv run --script tests/development_browser.py ./orux-web` against a freshly built binary for restart/reset and production-isolation checks, and `uv run --script tests/air_browser.py` (with Air on `PATH` and port 7332 free) to drive real Air through Go, template, CSS and `.mjs` edits, a failed build and recovery on a temporary copy of the client. The existing `tests/browser.py` also accepts `--dev` to run its server, API, authoring, approval and live-execution journeys in development mode. Expected EventSource disconnect/reconnect messages may appear in browser DevTools while Air restarts; they are not CSP failures.

## Publish a release

For a PR into `main`, increment the numeric `Version` in `Directory.Build.props`, and add `docs/releases/vX.Y.Z.md`. Automatic qualification runs once when a commit lands on `main`. For pre-merge qualification, select **Framework qualification → Run workflow** in Actions and choose the branch. Manual runs do not publish. After merge, GitHub Actions qualifies the merged commit, verifies the archives and publishes the corresponding GitHub release and tag. The release contains the server and web installers, Linux x64 and ARM64 archives, and a combined checksum manifest. Direct pushes qualify without publishing.

## Development state

Incompatible pre-release databases and workflow formats require new development state. Stop the server, preserve the original directory and select a fresh private `ORUX_STATE` directory. Keep the old binaries with their paired databases for inspection. Recreate or republish old untyped or pre-Context activity definitions as explicit typed workflows. For installed systems, follow [backup and migration](administration.md#back-up-and-restore).

### Native completion delivery

The single-host runtime uses Elsa's distributed bookmark queue worker with no processing throttle. Native bounded wake signals, durable queue storage, workflow/queue locks and periodic recovery remain active. `ORUX_BOOKMARK_THROTTLE_MS` accepts 0–500 (default 0) for controlled diagnostics or rollback. It is a processing throttle, not an idle polling interval. The production default is zero; do not change durability boundaries to reduce latency.

## Performance workloads

Cylon `concept:engineering/performance` lists the maintained reproduction scripts. Run them with Release builds and record the environment alongside measurements.
