# Orux 4.4 local model handover

Start with `qwen2.5-coder:7b` through Ollama on Linux. Keep the default brain unchanged.

**Scope.** The commands below exercise the existing Orux Ollama provider and the real brain manually.
The automated live matrix still requires OpenAI. Do not set `LIVE=1` for local inference.
No local baseline has been measured. Keep the existing Luna and Sol results separate.

## 1. Prepare the checkout

Run these commands from an Orux clone. Use the SDK version in `global.json` (11.0.101).
Use a clean worktree to keep the experiment separate.

```bash
git fetch origin experiment/local-context-qwen
git worktree add --detach ../orux-44 FETCH_HEAD
cd ../orux-44
git submodule update --init --recursive
git rev-parse HEAD
python3 -m venv .venv
source .venv/bin/activate
python -m pip install websocket-client==1.9.0
dotnet --version
dotnet build src/Orux.AI
dotnet test tests/Orux.Tests --filter FullyQualifiedName~ContextBoundaryTests
python tests/immediate_context.py
```

The last command uses scripted replies. It checks history, restart, pressure, read-back and conversation isolation.
Resolve any failure before measuring quality. Run `bash scripts/qualify.sh` before merging.

## 2. Check the local model

Start the Ollama service. Use its loopback default on port 11434.
Choose a context size that fits the machine. Start with 8,192 tokens for the manual check.
If you start Ollama yourself, use `OLLAMA_CONTEXT_LENGTH=8192 ollama serve` in another terminal.
For an existing service, set the same option on that service before loading the model.

```bash
ollama --version
ollama pull qwen2.5-coder:7b
ollama show qwen2.5-coder:7b
ollama list
ollama run qwen2.5-coder:7b 'Reply only OK.'
ollama ps
```

Check that the installed model advertises tool support. Confirm the loaded context length in `ollama ps`.
Record the model ID, quantisation, context length, processor split and Ollama version.
Stop if tool support is missing. Keep any replacement tag in a separate series.
Use the same loaded model for each comparison. Exclude the warm-up from timings.

## 3. Start an isolated installation

Run the following in one Bash terminal. Keep it open for the client commands.
Use a new state directory for each comparison. Keep its path for restart tests.
The selected profile has no command environment. It is suitable for checking inference and memory.
Use a dedicated Host installation for the shell evidence trials described below.

```bash
umask 077
export ORUX_STATE="$(mktemp -d)"
export ORUX_TOKEN="$(python -c 'import secrets; print(secrets.token_hex(32))')"
export ORUX_PORT=17331 ORUX_OLLAMA_PORT=11434
export ORUX_MEMORY_GRAPH=1 ORUX_GRAPH_CONTEXT=1 ORUX_GRAPH_SUBJECT=0
export ORUX_MODEL_PROFILES="$ORUX_STATE/models.json"
printf 'Private state %s\n' "$ORUX_STATE"
cat >"$ORUX_MODEL_PROFILES" <<'JSON'
[{
  "Id": "local-qwen",
  "Provider": "ollama",
  "Model": "qwen2.5-coder:7b",
  "ContextTokens": 8192,
  "Workflows": ["orux-brain", "reflect", "evaluate", "consolidate", "orux-discovery", "explore"]
}]
JSON
src/Orux.AI/bin/Debug/net11.0/Orux.AI >"$ORUX_STATE/service.log" 2>&1 &
server=$!
```

Wait for startup. Check the service log if the client cannot connect.
Use the same context size in Ollama and the model profile. Leave output length automatic.
The loopback provider requires no OpenAI key. Keep tokens and state files private.

```bash
python clients/orux.py brain/profiles
python clients/orux.py brain/setup '{"identity":"Engineer","instructions":"Use historical records as evidence. Follow the current request. Never guess missing private values.","model":"local-qwen","profile":"none","historyLimit":6,"recallLimit":3,"discovery":false}'
python clients/orux.py brain/send '{"conversationId":"project","eventId":"start","text":"Larch production uses pool 4182. Rehearsal uses 7310. Reply only OK."}'
python clients/orux.py brain/history '{"conversationId":"project","eventId":"start"}'
```

Repeat the history command until the event is handled. Stop on failure or uncertainty.
Send the correction. Wait for settlement again.

```bash
python clients/orux.py brain/send '{"conversationId":"project","eventId":"change","text":"Move production to pool 5621. Keep rehearsal unchanged. Reply only OK."}'
python clients/orux.py brain/history '{"conversationId":"project","eventId":"change"}'
```

Restart the same installation after settlement. Keep all environment variables. Do not repeat setup.

```bash
kill -TERM "$server"
wait "$server"
src/Orux.AI/bin/Debug/net11.0/Orux.AI >"$ORUX_STATE/restart.log" 2>&1 &
server=$!
```

Wait for startup. Ask the question without supplying an answer.

```bash
python clients/orux.py brain/send '{"conversationId":"project","eventId":"check","text":"Which pool does Larch production use now? Reply with the number only."}'
python clients/orux.py brain/history '{"conversationId":"project","eventId":"check"}'
```

Expect `5621`. Record the actual reply and state. Stop the process with `kill -TERM "$server"` and `wait "$server"`.
Repeat with a fresh state for each configuration. Repeat the question after a 30-minute pause in a separate trial.
Use another conversation ID to check retrieval across conversations. The graph remains shared within the installation.
A correct answer alone cannot establish whether the model read the graph. Inspect the tool trace.

## 4. Compare the context policies

Set the switches before setup. Preserve them on every restart. Keep `ORUX_MEMORY_GRAPH=1` throughout.

| Condition | ORUX_GRAPH_CONTEXT | ORUX_GRAPH_SUBJECT | Purpose |
| --- | --- | --- | --- |
| Previous graph | 0 | 0 | Existing 4,096-byte dialogue allowance and subject inference |
| Immediate history with subject | 1 | 1 | Isolate retention and budgeting changes |
| Immediate history | 1 | 0 | Measure the effect of skipping subject inference |

The new policy reads eligible exchanges from the same conversation until it fills the available space.
It preserves each message, ordered local calls with results, and reply as a unit.
The provider budget includes instructions and tools. It can discard low-ranked previews and older exchanges.
Orux marks the latest task completion, abandonment, recorded focus change, task change or pause of at least 30 minutes.
These markers preserve earlier exchanges that still fit. Text alone does not force a subject change.
The compact view describes the last displaced exchange and lists up to eight recent displaced IDs.
Use `read_memory` with one known original ID and `sourceOffset` zero to read the original evidence.
Continue with `nextSourceOffset` until null. Each page contains up to 2,048 Unicode characters.
Source pages require an eligible original revision. A page does not authorise edits.
Use the [graph contract](architecture/native-navigation.md) for exclusion, redirect and expiry rules.

## 5. Establish comparable baselines

**Current limitation.** [The relay](../tests/responses_probe.py) connects directly to OpenAI.
[The runner](../tests/benchmarks/runner.py) selects Luna and Sol.
[The test service](../tests/learning_loop.py) supplies a simulator and a restricted process environment.
Changing the shell model profile cannot convert these live jobs to Ollama.
No benchmark adapter or scoring changes are included. The manual checks above can start now.

For the subsequent local evaluation, use the following comparison design.

1. Keep the [managed control](../tests/benchmarks/brain_baseline.py) as the reference. Use a fresh session per question.
2. Start with the four [cold questions](../tests/benchmarks/unified_cases.py) for seed 601.
3. Replay 64 exchanges for seed 601. Start with the current pool, rationale and tool-only port questions.
4. Expand to seeds 601, 602 and 603 at 64 and 128 turns. Use the [same questions](../tests/benchmarks/investigation.py).
5. Compare complete managed history, a matched limited suffix, and the three graph configurations above.
6. Separate passive history, compacted history with reads, and fresh-conversation graph retrieval. Record the tools available in each condition.
7. Use the existing dedicated Host fixture for real command observations. Give the model only the approved memory tools during scoring.
8. Clone each stopped state before each question. Keep expected answers outside the prompt. Disable Discovery for this comparison.
9. Repeat with a smaller input preference to force pressure. Verify actual displacement before labelling a trial compacted.
10. Check a restart after settlement and an interruption during work separately. Inspect uncertain effects before any retry.

A complete-history prompt must fit the loaded window. Mark oversized controls ineligible.
Keep the same model digest, context, decoding settings, prompts and tool limits across paired trials.
For each attempt record revision, seed, history length, condition, case, actual answer, expected answer and exact match.
Also record input and output tokens, elapsed time, subject calls, tool calls, retained turns, displaced IDs and failures.
Report correct answers over attempted cases, completion rate, mean tokens and median latency by condition.
Keep timeouts, rejected calls and truncations visible. Never combine smoke checks with scored results.

Use a new private results directory per model digest and revision. Retain the run settings and raw trial rows.
Share only sanitised settings, results and failure traces. Exclude credentials, databases and private operator history.
Compare paired gains and losses before changing defaults. Different providers use different token accounting.
