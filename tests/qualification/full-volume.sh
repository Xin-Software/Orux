#!/usr/bin/env bash
set -euo pipefail
volume=$(mktemp -d)
trap 'rmdir "$volume"' EXIT
if [[ ${GITHUB_ACTIONS:-} == true ]]; then
    # Ubuntu runner policy can deny user namespaces to unshare. Keep the server unprivileged.
    sudo mount -t tmpfs -o "size=32m,mode=0700,uid=$(id -u)" tmpfs "$volume"
    trap 'sudo umount "$volume"; rmdir "$volume"' EXIT
    python3 tests/infrastructure.py disk "$1" "$volume"
    exit
fi
# Mount only inside a disposable user and mount namespace.
unshare -Urm bash -ec '
    mount -t tmpfs -o size=32m,mode=0700 tmpfs "$1"
    exec python3 tests/infrastructure.py disk "$2" "$1"
' bash "$volume" "$1"
