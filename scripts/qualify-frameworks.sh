#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet restore Orux.slnx
for configuration in Debug Release; do
    dotnet build Orux.slnx -c "$configuration" --no-restore
done
dotnet test tests/Orux.Tests -c Release --no-build
for rid in linux-x64 linux-arm64; do
    for host in Service AI; do
        dotnet publish "src/Orux.$host" -c Release -r "$rid" --self-contained --no-restore
    done
done
python3 tests/workflow_scheduling.py
python3 tests/workflow_invocation.py
dotnet run --project tests/qualification/AgentFramework -c Release --no-build
