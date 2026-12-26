#!/usr/bin/env bash
# Run once on a disposable GitHub-hosted Ubuntu runner, before injecting the API key.
set -euo pipefail
test "${RUNNER_ENVIRONMENT:-}" = github-hosted
test "${RUNNER_OS:-}" = Linux
test -z "${ORUX_TESTING_OPENAI_KEY:-}"
test ! -e /opt/orux
test ! -e /srv/orux-evaluation
sudo useradd -m -U developer
sudo cp -R src/Orux.AI/bin/Debug/net11.0 /opt/orux
sudo chmod -R go-w /opt/orux
sudo install -d -m 1770 -o "$(id -un)" -g developer /srv/orux-evaluation
# Protect runner control files, the local inference relay and instance metadata.
chmod 700 "$RUNNER_TEMP" "$GITHUB_WORKSPACE"
for firewall in iptables ip6tables; do
    sudo "$firewall" -I OUTPUT -o lo -m owner --uid-owner developer -j REJECT
done
sudo iptables -I OUTPUT -d 169.254.0.0/16 -m owner --uid-owner developer -j REJECT
sudo -u developer -- bash -ec '
    test "$(id -Gn)" = developer
    test ! -w /opt/orux/runtime/brain_host.py
    test -w /srv/orux-evaluation
    test ! -r "$1"
    test ! -r "$2"
    test ! -r "$3"
' bash "$GITHUB_WORKSPACE" "$RUNNER_TEMP" "/proc/$$/environ"
python3 tests/brain_host_accounts.py enabled
