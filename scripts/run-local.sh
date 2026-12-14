#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

[[ $# == 0 ]] || { echo "Usage: $0" >&2; exit 2; }
export PATH="$PATH:$PWD/artifacts/go/bin"
command -v go >/dev/null || { echo "Install Go as specified in clients/web/go.mod." >&2; exit 1; }
go_path=$(go env GOPATH)
export PATH="$PATH:${go_path%%:*}/bin"
command -v air >/dev/null || { echo "Run go install github.com/air-verse/air@v1.67.5" >&2; exit 1; }

output="$PWD/artifacts/local"
dotnet build src/Orux.AI -o "$output/server"

umask 077
home="${ORUX_DEV_HOME:-$HOME/.local/share/orux-dev}"
[[ $home == /* ]] || { echo "ORUX_DEV_HOME must be absolute." >&2; exit 2; }
export XDG_CONFIG_HOME="$home/config" XDG_DATA_HOME="$home/data"
unset ORUX_STATE
server=(dotnet "$output/server/Orux.AI.dll" --admin)
"${server[@]}" setup --non-interactive >/dev/null
address=http://127.0.0.1:7431
configured=$("${server[@]}" address)
if [[ $configured != "$address" ]]; then
    "${server[@]}" config set server.port 7431 >/dev/null
fi

children=()
stop() {
    if (( ${#children[@]} )); then
        kill "${children[@]}" 2>/dev/null || true
        wait
    fi
}
trap stop EXIT
trap 'exit 130' INT
trap 'exit 143' TERM HUP

"${server[@]}" run &
pid=$!
children+=("$pid")
# Check the PID so another installation cannot satisfy the readiness check.
deadline=$((SECONDS + 30))
until curl --noproxy '*' -fsSI --max-time 1 "$address/health/ready" 2>/dev/null |
    tr -d '\r' | grep -Fxiq "X-Orux-Pid: $pid"; do
    if ! kill -0 "$pid" 2>/dev/null || (( SECONDS >= deadline )); then
        echo "Orux failed to start at $address." >&2
        exit 1
    fi
    sleep .25
done
echo "Orux is ready at $address. Development files are in $home."
cd clients/web
ORUX_WEB_LOCAL_SERVER="$output/server/Orux.AI" GOTMPDIR="$output" air -build.args_bin="--port,7432" &
children+=("$!")
wait -n
