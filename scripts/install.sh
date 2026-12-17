#!/usr/bin/env bash
set -euo pipefail
umask 077
die() { echo "orux installer: $*" >&2; exit 1; }
version=latest
profile=
check=false
dependencies=ask
while (($#)); do
    case "$1" in
        --install-dependencies) dependencies=install; shift ;;
        --skip-dependencies) dependencies=skip; shift ;;
        --check) check=true; shift ;;
        --version) version=${2:?Specify a version}; shift 2 ;;
        --profile) profile=${2:?Specify ai or core}; shift 2 ;;
        --help) echo 'Usage: install.sh [--version vX.Y.Z] [--profile ai|core] [--check] [--install-dependencies|--skip-dependencies]'; exit 0 ;;
        *) die "Unknown option $1" ;;
    esac
done
[[ $(uname -s) == Linux ]] || die 'Linux is required.'
case $(uname -m) in x86_64) rid=linux-x64;; aarch64|arm64) rid=linux-arm64;; *) die 'Unsupported CPU architecture.';; esac
echo "Platform: $rid"
library=${ORUX_INSTALL_ROOT:-$HOME/.local/lib/orux}
bindir=${ORUX_BIN_DIR:-$HOME/.local/bin}
metadata=${XDG_STATE_HOME:-$HOME/.local/state}/orux
conf=${XDG_CONFIG_HOME:-$HOME/.config}/orux
data=${ORUX_STATE:-${XDG_DATA_HOME:-$HOME/.local/share}/orux}
unit=${XDG_CONFIG_HOME:-$HOME/.config}/systemd/user/orux.service
for path in "$library" "$bindir" "$metadata" "$conf" "$data" "$unit"; do
    [[ $path =~ ^/[a-zA-Z0-9_./\ -]+$ && $(realpath -ms -- "$path") == "$path" ]] || die "Unsupported installation path: $path"
done
for directory in "$library" "$metadata" "$conf" "$data"; do
    [[ $(realpath -m -- "$directory") == "$directory" ]] || die "Symlinked application directory: $directory"
    if [[ -e "$directory" ]]; then
        [[ -d "$directory" && $(stat -c %u "$directory") == "$EUID" ]] || die "Unsafe application directory: $directory"
        mode=$(stat -c %a "$directory")
        if [[ $directory == "$conf" || $directory == "$data" ]]; then
            [[ $mode == 700 ]] || die "Expected mode 0700 on $directory"
        else
            (( (8#$mode & 022) == 0 )) || die "Group/world-writable directory: $directory"
        fi
    fi
done
if ! $check; then
    mkdir -p "$library/versions" "$metadata"
    exec 9>"$library/.install.lock"
    flock -x 9
fi
if [[ -e "$unit" ]] && ! grep -qx '# Managed by orux' "$unit"; then die 'Existing unmanaged service. Follow the migration guide before installing.'; fi
if [[ -e "$bindir/orux" || -L "$bindir/orux" ]]; then
    [[ -L "$bindir/orux" && $(readlink "$bindir/orux") == "$library/current/orux" ]] || die 'CLI path is already in use.'
fi
if [[ -e "$library/current" ]]; then
    [[ -f "$library/current/PROFILE" && -f "$library/current/VERSION" ]] || die 'Unrecognised current installation.'
    old=$(<"$library/current/PROFILE")
    [[ -z $profile || $profile == "$old" ]] || die 'Uninstall before changing the deployment profile.'
    profile=$old
fi
profile=${profile:-ai}
case "$profile" in ai) app=ai;; core) app=service;; *) die 'Choose ai or core.';; esac
base=${ORUX_RELEASE_BASE:-https://github.com/Xin-Software/orux/releases}
fetch() { curl -fLsS --retry 3 --connect-timeout 10 "$@"; }
repo=Xin-Software/orux
private_download=false
if [[ $version == latest ]]; then
    if url=$(fetch -o /dev/null -w '%{url_effective}' "$base/latest"); then
        version=${url##*/}
    elif [[ $base == "https://github.com/$repo/releases" ]] && command -v gh >/dev/null; then
        version=$(gh release view --repo "$repo" --json tagName --jq .tagName)
        private_download=true
    else
        die 'Cannot resolve the latest release. Private releases require authenticated gh or an operator-provided release mirror.'
    fi
fi
version=v${version#v}
[[ $version =~ ^v[0-9]+\.[0-9]+\.[0-9]+$ ]] || die 'Expected a stable release vX.Y.Z.'
echo "Selected release: $version ($profile)"
prepare_sandbox() {
    if ! $check && [[ $dependencies != skip && -f "$1/deploy/sandbox-dependencies.sh" ]]; then
        bash "$1/deploy/sandbox-dependencies.sh" "$dependencies"
    fi
}
if [[ -f "$library/current/VERSION" ]]; then
    prior=$(<"$library/current/VERSION")
    echo "Installed version: $prior"
    if [[ $version == "$prior" && ! -f "$metadata/activation-pending" ]]; then
        prepare_sandbox "$library/current"
        echo "$version ($profile) is installed."
        exit 0
    fi
    [[ $(printf '%s\n' "$prior" "$version" | sort -V | tail -1) == "$version" ]] || die 'Downgrade requires an explicit database restore.'
fi
if $check; then echo "Installation available. Run orux update to install."; exit 0; fi
previous=$(readlink -f "$library/current" || true)
stage=$(mktemp -d "$library/.stage.XXXXXXXX")
pid=
cleanup() { if [[ -n $pid ]]; then kill "$pid" 2>/dev/null || true; wait "$pid" 2>/dev/null || true; fi; rm -rf -- "$stage"; }
trap cleanup EXIT
name=orux-$app-${version#v}-$rid
asset() {
    local flags=(-sS)
    if [[ -t 2 && $1 == *.tar.gz ]]; then flags=(--no-silent --progress-bar); fi
    if ! $private_download && fetch "${flags[@]}" "$base/download/$version/$1" -o "$2"; then return; fi
    if [[ $base == "https://github.com/$repo/releases" ]] && command -v gh >/dev/null; then
        gh release download "$version" --repo "$repo" --pattern "$1" --output "$2" --clobber
    else die "Cannot download $1 from $version."; fi
}
echo "Downloading release and checksums…"
asset SHA256SUMS "$stage/checksums"
asset "$name.tar.gz" "$stage/$name.tar.gz"
echo "Verifying archive…"
digest=$(awk -v file="$name.tar.gz" '$2 == file {print $1}' "$stage/checksums")
[[ $digest =~ ^[a-fA-F0-9]{64}$ ]] || die 'Missing or ambiguous archive checksum.'
(cd "$stage"; printf '%s  %s.tar.gz\n' "$digest" "$name" | sha256sum -c -)
# Reject links, devices, traversal, escaped names, and unexpected archive roots before extraction.
LC_ALL=C tar -tzf "$stage/$name.tar.gz" --quoting-style=escape | awk -v prefix="$name/" 'index($0,prefix)!=1 || /(^|\/)\.\.?($|\/)|\\/ {bad=1} END {exit bad}' || die 'Unsafe archive path.'
LC_ALL=C tar -tvzf "$stage/$name.tar.gz" | awk '!/^[-d]/ {bad=1} END {exit bad}' || die 'Unexpected archive member type.'
tar -xzf "$stage/$name.tar.gz" -C "$stage" --no-same-owner --no-same-permissions
release=$stage/$name
[[ -x "$release/orux" && $(<"$release/VERSION") == "$version" && $(<"$release/PROFILE") == "$profile" ]] || die 'Archive identity mismatch.'
# Verify the staged binary reaches readiness with isolated data before switching a running service.
echo "Testing startup with temporary data…"
mkdir -p "$stage/probe"
port=$((20000 + RANDOM))
env -i HOME="$stage/probe" PATH="$PATH" "$release/orux" setup --non-interactive >"$stage/setup.log"
env -i HOME="$stage/probe" PATH="$PATH" "$release/orux" run --port "$port" >"$stage/probe.log" 2>&1 &
pid=$!
ready() { curl --noproxy '*' -fsSI --max-time 1 "http://127.0.0.1:$1/health/ready" 2>/dev/null | tr -d '\r' | grep -Fxiq "X-Orux-Pid: $2"; }
wait_ready() { for ((i=0; i<100; i++)); do kill -0 "$2" 2>/dev/null || return 1; if ready "$1" "$2"; then return 0; fi; sleep 0.2; done; return 1; }
wait_ready "$port" "$pid" || die 'Staged service failed readiness. Existing installation preserved.'
kill "$pid"; wait "$pid" || true; pid=
if [[ -f "$conf/config.toml" ]]; then "$release/orux" config validate; fi
if [[ -f "$data/orux.db" || -f "$data/elsa.db" ]]; then
    echo "Checking existing databases for integrity and recognised incompatibilities…"
    binary="$release/bin/Orux.AI"; [[ $profile == ai ]] || binary="$release/bin/Orux.Service"
    "$binary" --admin upgrade-preflight || die 'Existing state failed preflight. Current binaries retained. Inspect orux doctor.'
fi
running=false
systemd=false
if command -v systemctl >/dev/null && systemctl --user show-environment >/dev/null 2>&1; then
    systemd=true
    if systemctl --user is-active --quiet orux.service; then running=true; fi
elif [[ -f "$unit" ]]; then die 'Cannot determine the running state of the registered user service.'; fi
prepare_sandbox "$release"
mkdir -p "$bindir" "$data" "$conf" "$data"/{skills,workflows,workspaces}
target=$library/versions/$version-$profile
# A failed activation can be retried using the same verified immutable release.
if [[ -e "$target" ]]; then
    [[ -f "$target/ARCHIVE-SHA256" && $(<"$target/ARCHIVE-SHA256") == "$digest" ]] || die 'Existing version directory differs from the verified release.'
else
    echo "$digest" >"$release/ARCHIVE-SHA256"
    mv -- "$release" "$target"
fi
if [[ -f "$metadata/activation-pending" ]]; then
    read -r pending wanted < "$metadata/activation-pending"
    [[ $pending == "$version" ]] || die "Finish activation of $pending first."
    [[ $wanted != true ]] || running=true
fi
echo "$version $running" >"$metadata/activation-pending"
ln -s "versions/$version-$profile" "$stage/current"
mv -Tf "$stage/current" "$library/current"
[[ -L "$bindir/orux" ]] || ln -s "$library/current/orux" "$bindir/orux"
if $systemd; then
    echo "Registering user service…"
    mkdir -p "$(dirname "$unit")"
    sed -e "s|@CLI@|\"$bindir/orux\"|" -e "s|@DATA@|\"$data\"|" "$target/deploy/orux.service" >"$stage/unit"
    for variable in XDG_CONFIG_HOME XDG_DATA_HOME XDG_STATE_HOME XDG_CACHE_HOME ORUX_STATE; do
        if [[ -n ${!variable:-} ]]; then
            [[ ${!variable} =~ ^/[a-zA-Z0-9_./\ -]+$ ]] || die "Unsupported $variable path"
            sed -i "/^\[Service\]$/a Environment=\"$variable=${!variable}\"" "$stage/unit"
        fi
    done
    install -m 600 "$stage/unit" "$unit"
    systemctl --user daemon-reload
fi
printf '{"version":"%s","profile":"%s","architecture":"%s"}\n' "$version" "$profile" "$rid" >"$metadata/.installation.tmp"
mv "$metadata/.installation.tmp" "$metadata/installation.json"
if $running; then
    echo "Restarting the active service and checking readiness…"
    systemctl --user restart orux.service
    binary="$target/bin/Orux.AI"; [[ $profile == ai ]] || binary="$target/bin/Orux.Service"
    address=$("$binary" --admin address)
    main=$(systemctl --user show orux.service -p MainPID --value)
    wait_ready "${address##*:}" "$main" || die 'Updated service failed readiness. Inspect orux logs. Previous binaries retained; verify database compatibility before recovery.'
fi
rm -f -- "$metadata/activation-pending"
# Retain the last working release. Only prune directories created by this installer.
if [[ -n "$previous" && "$previous" != "$target" ]]; then
    for directory in "$library"/versions/*; do
        [[ "$directory" != "$target" && "$directory" != "$previous" && ! -L "$directory" &&
            -f "$directory/ARCHIVE-SHA256" && -x "$directory/orux" &&
            "$(basename "$directory")" =~ ^v[0-9]+\.[0-9]+\.[0-9]+-(core|ai)$ ]] || continue
        rm -rf -- "$directory"
    done
fi
echo "Installed Orux $version ($profile)."
if [[ -f "$conf/config.toml" ]]; then echo "Run orux status to inspect the service."; else echo "Next: orux setup"; fi
case ":$PATH:" in *":$bindir:"*) ;; *) echo "Add $bindir to PATH.";; esac
