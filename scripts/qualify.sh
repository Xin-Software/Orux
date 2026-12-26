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
        ./scripts/qualify-frameworks.sh
        ./scripts/test-services.sh
        ;;
    native|operational) exec bash tests/qualification/packaged.sh "$mode" ;;
    *) echo "Usage: $0 [quick|full|native|operational]" >&2; exit 2 ;;
esac

quick=(
    brain subject_stage dialogue brain_context checkpoint_recovery memory_graph discovery_graph
    task_effort workflow_authoring workflow_loops
)
extended=(
    callable_brain brain_sections dialogue_attention dialogue_recall conversation_blocks
    cache_boundaries discovery explore brain_resources weekly operating personal_learning
    brain_profiles brain_recovery experience forecast_reviews decisions cognition recall
    procedures delegate_workflow attention commitments learning brain_management publication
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
    for profile in host sandbox; do
        python3 tests/learning_loop.py --profile "$profile"
    done
fi
if [[ "$mode" == quick ]]; then
    exit 0
fi

if [[ "$(uname -s)" == Linux && "$EUID" != 0 ]]; then
    python3 tests/execution_pressure.py
    python3 tests/effort_checks.py
    python3 tests/estimation_checks.py
    (
        script="$PWD/tests/developer_continuity.py"
        results=$(mktemp -d)
        trap 'rm -rf -- "$results"' EXIT
        cd "$results"
        python3 "$script"
    )
    for profile in host sandbox; do
        python3 tests/autonomous.py --profile "$profile"
        python3 tests/delayed_learning.py --profile "$profile"
    done
fi
python3 tests/brain_evaluation.py --scripted
python3 tests/qualification/ModuleAuthoring/verify.py
# The design-time formatter needs the same switch diagnostic suppressor as lint.
dotnet build lint/Orux.Lint.csproj
dotnet format Orux.slnx --no-restore --verify-no-changes --severity warn
python3 tests/administration.py
python3 tests/registered_tools.py
./orux/check.sh
python3 -B tests/python_library.py
./scripts/package-release.sh
./tests/install.sh
./tests/qualification/systemd-user.sh
