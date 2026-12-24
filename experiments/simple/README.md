# Orux Simple

An independent Linux application for comparing a small interpreter with the Orux implementation at
[feature/brain, e9a75a2](https://github.com/Xin-Software/Orux/tree/e9a75a2a9e1e54445ba0e45c5fee51337db7715a).
It uses the reference DefaultBrain.json and its row, route and binding conventions.
It has its own database. Never point it at an existing Orux database.

## Start

Use Python 3.11 or later. From the repository root, run these commands.

```sh
cd experiments/simple
python3 -m venv .venv
. .venv/bin/activate
python -m pip install -r requirements.txt
python -m unittest -v
python server.py
```

Open [the workspace](http://127.0.0.1:7431). Paste the operator token from the terminal.
Select **confirm** in Sessions. Enter an agenda and run the workflow.
Open Requests and approve it. The session displays your agenda.
Try stopping and restarting the server before you approve. Reconnect with the new token.

Open **Workflows** to duplicate a workflow. Select a step to edit its title, text or routes.
Use JSON for new rows and bindings. Save, check and try the draft before publishing.
Each test session pins its draft. Published runs retain their revision after subsequent edits.

## Inference

Set OPENAI_API_KEY before starting the server. Under **Brain**, set an identity, instructions and a Responses API model.
Select **Enable with no shell**. This selects the published orux-brain revision.
Set ORUX_MODEL separately for ordinary inference workflows and the agent example.
Use ORUX_RESPONSES_URL only with a trusted compatible endpoint. It receives your API key and prompts.
Discovery can make additional paid calls. It starts paused until installed and enabled.
The default weekly allowance is 35 million estimated and reported tokens. Set ORUX_WEEKLY_TOKENS to adjust it.
This estimate cannot enforce a financial spending limit.

## Operator API

Set ORUX_TOKEN in both terminals to reuse a token. ORUX_PORT defaults to 7431.
ORUX_DB defaults to simple.sqlite in the working directory.
The CLI calls the authenticated JSON-RPC WebSocket. Use the same method names as in [the reference](../../docs/api.md).

```sh
python cli.py workflow/list
python cli.py run/submit '{"workflow":"echo","input":{"prompt":"Hello"},"idempotencyKey":"demo"}'
python cli.py run/list
python cli.py brain/status
python cli.py brain/send '{"conversationId":"operator","eventId":"one","text":"What can you do?"}'
python cli.py brain/history '{"conversationId":"operator"}'
```

The browser uses POST /rpc/{method}. REST, WebSocket and this HTTP adapter share one dispatcher.
See server.py for routes, api.py for commands, and store.py for supported activity names.
Use execution/subscribe or GET /v1/executions/{id}/changes to observe revisions.

## Trust boundary

Run one process under a dedicated unprivileged account. Keep it on loopback.
The operator token grants all operations. Trust every operator, workflow and provider.
SQLite stores prompts, results and tool evidence in plain text. Use a private directory.
Document removal does not erase execution history or backups.

Host requires ORUX_HOST_DIR and explicit selection on a session or through brain/profile.
Host executes Bash with the server account's full permissions. The working directory provides no isolation.
A Host command can access other files and credentials available to the account.
Leave Host disabled when handling untrusted data. Discovery has no shell.
Cancellation stops further steps. An external operation already in progress can still complete.

## Design and trade-offs

One worker advances one persisted row at a time. Pure steps, decisions and child completion commit in SQLite transactions.
Human requests release the worker. Provider and Host calls occupy it until they return.
Before an external call, the worker saves the executing state.
A restart marks interrupted effects uncertain and disables an affected brain.
Inspect the effect before using brain/restore with target current or session/continue.
Neither command retries the uncertain effect.

| Surface | Implemented | Main differences |
| --- | --- | --- |
| Browser | Sessions, requests, workflow editing, conversations, memory, execution inspection | Form and JSON editing, no full canvas or remote profiles |
| Workflows | Revision checks, draft tests, publication, typed input and outcomes, decisions, conditions, variables, pinned children | Sequential paths, limited activity and binding catalogue, no parallel scheduling or Elsa imports |
| Brain | Subject inference, recent dialogue, focus, recall, remembering, predictions, repair, reviewable beliefs, Discovery and usage | Direct tools replace most cognitive workflows. No autonomous delegation, deferred wake or complete learning policy |
| Storage | SQLite, document schemas, corrections, revision history and evidence links | Lexical search, small datasets, no migration of existing Orux data |
| Operations | Bearer token, REST subset, JSON-RPC, SSE, Host and no-environment profiles | No Sandbox, scoped grants, external events, named providers, remote workspaces or full audit API |

The reference brain declares additional tool names. The interpreter exposes only the implemented subset.
The same graph can therefore produce different decisions. Existing clients can require extra fields or methods.
The contract test checks selected REST responses against the repository OpenAPI schemas.
The other tests use temporary databases, scripted replies, a local provider and a harmless Host command.
They require no live model credentials.
