#!/usr/bin/env bash
# Exercise the published native archive, offline, with a private user-manager test double.
set -euo pipefail
root=$(cd "$(dirname "$0")/.." && pwd)
version=v$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' "$root/Directory.Build.props")
case $(uname -m) in x86_64) rid=linux-x64;; aarch64) rid=linux-arm64;; esac
temp=$(mktemp -d)
export HOME=$temp/home XDG_CONFIG_HOME=$temp/config XDG_DATA_HOME=$temp/data XDG_STATE_HOME=$temp/state
unset ORUX_STATE ORUX_BIN_DIR ORUX_INSTALL_ROOT
export ORUX_RELEASE_BASE=file://$temp/releases
export PATH="$temp/mock:$HOME/.local/bin:$PATH"
trap 'if [[ -f $temp/pid ]]; then kill "$(cat "$temp/pid")" 2>/dev/null || true; fi; rm -rf "$temp"' EXIT
mkdir -p "$HOME" "$temp/mock" "$temp/releases/download"
ln -s "$root/artifacts/$version" "$temp/releases/download/$version"
cat >"$temp/mock/systemctl" <<'SH'
#!/usr/bin/env bash
set -eu
shift
case "$1" in
    show-environment|daemon-reload) exit 0;;
    is-active)
        if test -f "$TEST_PID" && kill -0 "$(<"$TEST_PID")" 2>/dev/null; then [[ $2 == --quiet ]] || echo active; exit 0; fi
        [[ $2 == --quiet ]] || echo inactive; exit 3;;
    is-failed) test -f "$TEST_PID.failed";;
    is-enabled) if [[ -f "$TEST_PID.enabled" ]]; then echo enabled; else echo disabled; fi;;
    enable) touch "$TEST_PID.enabled";;
    show) cat "$TEST_PID";;
    restart|start)
        [[ ! -f "$TEST_PID.failed" ]] || exit 0
        if [[ -f $TEST_PID ]]; then
            kill "$(<"$TEST_PID")"
            for _ in {1..100}; do
                ! curl -fsS "http://127.0.0.1:$ORUX_PORT/health/ready" >/dev/null 2>&1 && break
                sleep .1
            done
        fi
        orux run >"$TEST_PID.log" 2>&1 9>&- &
        echo $! >"$TEST_PID";;
    disable) rm -f "$TEST_PID.enabled"; if [[ $2 == --now && -f $TEST_PID ]]; then kill "$(<"$TEST_PID")"; rm "$TEST_PID"; fi;;
    *) exit 2;;
esac
SH
chmod +x "$temp/mock/systemctl"
export TEST_PID=$temp/pid ORUX_PORT=$((20000 + RANDOM))
install_app() { bash "$root/scripts/install.sh" "$@"; }
install_app --profile core --version "$version" --skip-dependencies
test -f "$HOME/.local/lib/orux/current/deploy/sandbox-dependencies.sh"
orux update --version "$version" --check --install-dependencies | grep -F 'is installed.'
orux update --version "$version" --skip-dependencies | grep -F 'is installed.'
orux setup --non-interactive
test ! -f "$TEST_PID"
orux enable
test -e "$TEST_PID.enabled" && test ! -f "$TEST_PID"
orux disable
test ! -e "$TEST_PID.enabled"
touch "$TEST_PID.failed"
if orux start >"$temp/start-failure" 2>&1; then exit 1; fi
grep -F 'orux logs' "$temp/start-failure"
rm "$TEST_PID.failed"
orux version | grep -x core
touch "$XDG_DATA_HOME/orux/workflows/keep"
sum=$(sha256sum "$XDG_CONFIG_HOME/orux/"{config.toml,auth.json})
install_app --version "$version"
test "$sum" = "$(sha256sum "$XDG_CONFIG_HOME/orux/"{config.toml,auth.json})"
if install_app --version "$version" --profile ai; then exit 1; fi
# Synthetic later release of the same executable exercises activation without a public tag.
next=v99.0.0
dest=$temp/releases/download/$next
mkdir "$dest"
old=orux-service-${version#v}-$rid
name=orux-service-${next#v}-$rid
tar -xzf "$root/artifacts/$version/$old.tar.gz" -C "$temp"
mv "$temp/$old" "$temp/$name"
echo "$next" > "$temp/$name/VERSION"
echo corrupt > "$dest/$name.tar.gz"
(cd "$dest"; sha256sum "$name.tar.gz" > SHA256SUMS)
if orux update --version "$next"; then exit 1; fi
orux version | grep -Fx "$version"
tar -czf "$dest/$name.tar.gz" -C "$temp" "$name"
if orux update --version "$next"; then exit 1; fi
(cd "$dest"; sha256sum "$name.tar.gz" > SHA256SUMS)
orux start
for _ in {1..100}; do if curl -fsS "http://127.0.0.1:$ORUX_PORT/health/ready" >/dev/null 2>&1; then break; fi; sleep .1; done
before=$(cat "$TEST_PID")
# Exercise the real upgrade entry point against a valid SQLite pair with an unsupported ledger revision.
mkdir -m 700 "$temp/newer-state"
python3 - "$temp/newer-state" <<'PYTEST'
from pathlib import Path
import sqlite3, sys
for name in ("orux.db", "elsa.db"):
    db = sqlite3.connect(Path(sys.argv[1]) / name)
    db.execute("PRAGMA user_version=999" if name == "orux.db" else "CREATE TABLE sample(value)")
    db.close()
PYTEST
if ORUX_STATE="$temp/newer-state" orux update --version "$next" >"$temp/rejected-update" 2>&1; then exit 1; fi
grep -F 'Existing state failed preflight' "$temp/rejected-update"
test "$before" = "$(cat "$TEST_PID")"
orux version | grep -Fx "$version"
orux status --json >"$temp/status"
python3 - "$temp/status" <<'PYTEST'
import json, sys
summary = json.load(open(sys.argv[1]))
assert summary["Ready"] and summary["Profile"] == "core", summary
assert summary["Active executions"] == 0 and summary["Memory (MiB)"] > 0
PYTEST
orux update --check --version "$next" | grep 'Installation available'
test "$before" = "$(cat "$TEST_PID")"
orux version | grep -Fx "$version"
versions="$HOME/.local/lib/orux/versions"
mkdir "$versions/v0.0.1-core" "$versions/unmanaged"
touch "$versions/v0.0.1-core/ARCHIVE-SHA256" "$versions/v0.0.1-core/orux" "$versions/unmanaged/keep"
chmod +x "$versions/v0.0.1-core/orux"
orux update --version "$next"
test -d "$versions/$version-core" && test ! -e "$versions/v0.0.1-core" && test -f "$versions/unmanaged/keep"
test "$before" != "$(cat "$TEST_PID")"
test "$sum" = "$(sha256sum "$XDG_CONFIG_HOME/orux/"{config.toml,auth.json})"
test -f "$XDG_DATA_HOME/orux/workflows/keep" && test -s "$XDG_DATA_HOME/orux/orux.db"
orux uninstall
test -s "$XDG_CONFIG_HOME/orux/auth.json" && test -f "$XDG_DATA_HOME/orux/workflows/keep"
install_app --version "$version"
orux version | grep -x ai
test ! -f "$TEST_PID"
echo 'Native install, checksum and extraction failures, upgrade, service lifecycle and preservation passed.'
