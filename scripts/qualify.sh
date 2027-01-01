#!/usr/bin/env bash
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 VSTEST_TELEMETRY_OPTEDIN=0
cd "$(dirname "$0")/.."
if (( $# > 1 )); then
    echo "Usage: $0 [quick|full|native|operational]" >&2
    exit 2
fi
mode=${1-full}
case "$mode" in
    quick)
        dotnet build Orux.slnx
        dotnet test tests/Orux.Tests --no-build
        ;;
    full)
        # Use the shared formatter and analyzer profile for all Orux projects.
        python3 scripts/lint.py
        ./scripts/qualify-frameworks.sh
        ./scripts/test-services.sh
        ;;
    native|operational) exec bash tests/qualification/packaged.sh "$mode" ;;
    *) echo "Usage: $0 [quick|full|native|operational]" >&2; exit 2 ;;
esac

quick=(
    brain immediate_context workflow_authoring workflow_loops
)
extended=(
    cache_boundaries weekly brain_profiles brain_recovery delegate_workflow brain_management publication
    grants documents operator_memory workflow_context context_capacity context_faults
    workflow_invocation session_contexts session_recovery workflow_outcomes workflow_templates
    workflow_builtins workflow_receipts workflow_scheduling workflow_construction
    workflow_native_memory workflow_cancellation workflow_operational workflow_background
    execution_records execution_record_notifications openai_session_smoke
)
run_suites() {
    local suite
    for suite in "$@"; do
        echo "Running $suite"
        python3 "tests/$suite.py"
    done
}

run_suites "${quick[@]}"
if [[ "$mode" == full ]]; then
    run_suites "${extended[@]}"
fi
if [[ "$(uname -s)" == Linux && "$EUID" != 0 ]]; then
    python3 tests/benchmarks/native_graph_smoke.py
    python3 tests/benchmarks/graph_isolation.py
fi
if [[ "$mode" == quick ]]; then
    exit 0
fi

if [[ "$(uname -s)" == Linux && "$EUID" != 0 ]]; then
    python3 tests/execution_pressure.py
    python3 tests/estimation_checks.py
fi
python3 tests/qualification/ModuleAuthoring/verify.py
python3 tests/administration.py
python3 tests/registered_tools.py
./orux/check.sh
python3 -B tests/python_library.py
./scripts/package-release.sh
./tests/install.sh
./tests/qualification/systemd-user.sh
