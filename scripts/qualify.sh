#!/usr/bin/env bash
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 VSTEST_TELEMETRY_OPTEDIN=0
cd "$(dirname "$0")/.."
if (( $# <= 1 )); then
    case ${1-full} in
        quick|full) exec python3 scripts/qualification.py "${1-full}" ;;
        native|operational) exec bash tests/qualification/packaged.sh "$1" ;;
    esac
fi
echo "Usage: $0 [quick|full|native|operational]" >&2
exit 2
