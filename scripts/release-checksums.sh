#!/usr/bin/env bash
# Generate a usable manifest for a client-only, server-only or combined staging directory.
set -euo pipefail
cd "$1"
exec 9<.
flock -x 9
shopt -s nullglob
installers=(install*.sh)
archives=(orux-*.tar.gz)
(( ${#installers[@]} > 0 && ${#archives[@]} > 0 ))
manifest=$(mktemp .checksums.XXXXXXXX)
trap 'rm -f "$manifest"' EXIT
sha256sum "${installers[@]}" "${archives[@]}" > "$manifest"
mv -f "$manifest" SHA256SUMS
