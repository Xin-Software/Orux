#!/usr/bin/env bash
set -euo pipefail
case "$1" in
    native|operational) ;;
    *) echo "Usage: ./scripts/qualify.sh [native|operational]" >&2; exit 2 ;;
esac
case "$(uname -m)" in
    x86_64) rid=linux-x64 ;;
    aarch64) rid=linux-arm64 ;;
    *) exit 2 ;;
esac
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Directory.Build.props)
archives="artifacts/v$version"
mkdir -p artifacts/operational
out=$(mktemp -d "artifacts/operational/$1.XXXXXXXX")
echo "Evidence directory: $out"
exec > >(tee "$out/$1.log") 2>&1
unset PYTHONOPTIMIZE
export PYTHONUNBUFFERED=1
uname -smr
python3 --version
git rev-parse HEAD
(cd "$archives" && sha256sum --check SHA256SUMS)
root=$(mktemp -d)
trap 'rm -rf -- "$root"' EXIT
for profile in service ai; do
    tar xzf "$archives/orux-$profile-$version-$rid.tar.gz" -C "$root"
done
service="$root/orux-service-$version-$rid/bin/Orux.Service"
ai="$root/orux-ai-$version-$rid/bin/Orux.AI"
if [[ $1 == native ]]; then
    python3 tests/operator_memory.py "$ai"
    python3 tests/infrastructure.py recovery "$service"
    bash .github/scripts/qualify-environments.sh "$ai"
else
    bash tests/qualification/full-volume.sh "$service"
    python3 tests/infrastructure.py memory "$ai"
    python3 tests/infrastructure.py settlement "$ai"
    python3 tests/performance.py "$service" "$ai" "$out"
    python3 tests/endurance.py "$ai" "${ORUX_SOAK_SECONDS:-900}" "$out/endurance.jsonl"
fi
