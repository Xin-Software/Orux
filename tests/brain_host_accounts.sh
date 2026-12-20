#!/usr/bin/env bash
# Opt-in Linux qualification. Only the disposable image build needs network access.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Directory.Build.props)
package="orux-ai-$version-linux-x64"
archive="artifacts/v$version/$package.tar.gz"
test -f "$archive"
test "$(podman info --format '{{.Host.Security.Rootless}}')" = true
image="localhost/orux-account-test-$$"

context=$(mktemp -d)
trap 'unlink "$context/Containerfile"; rmdir "$context"' EXIT
cat >"$context/Containerfile" <<'BUILD'
FROM docker.io/library/ubuntu:24.04
RUN apt-get update && DEBIAN_FRONTEND=noninteractive apt-get install -y sudo libicu74 python3 python3-websocket && useradd -m service && useradd -m developer
BUILD
podman build -t "$image" "$context"
trap 'unlink "$context/Containerfile"; rmdir "$context"; podman rmi "$image" >/dev/null' EXIT
tar cf - "$archive" clients/*.py tests/*.py | podman run --rm -i --network=none "$image" bash -ec '
mkdir /opt/orux
cd /opt
tar xf -
tar xzf "$1" --strip-components=2 -C orux "$2/bin"
runuser -u service -- python3 tests/brain_host_accounts.py disabled
echo "service ALL=(developer) NOPASSWD: /usr/bin/python3 -ISB /opt/orux/runtime/brain_host.py" >/etc/sudoers.d/brain
chmod 440 /etc/sudoers.d/brain
visudo -c
runuser -u service -- python3 tests/brain_host_accounts.py missing
runuser -u service -- python3 tests/brain_host_accounts.py enabled' bash "$archive" "$package"
