# Context and execution capacity

A workflow can carry more conversation than a model can process in one call. For example, keep a 300 KiB Context in a session and use a callable workflow to select the messages needed for a 32 KiB request. Configure that workflow on Custom Inference or Custom Agent and set the activity's `contextBytes` to 32768. The manager runs once before each substantive request. Its chosen successful outcome replaces working Context. Keep call IDs and matching results together. An unsuccessful manager, an invalid replacement or a request still over budget prevents dispatch.

See the [limits catalogue](limits.md) for weekly defaults and downstream constraints.

## Server settings

Use `[capacity]` in config.toml. Validate with `orux config validate` and restart. Values are whole bytes. Direct development hosts use `ORUX_CONTEXT_BYTES`, `ORUX_VALUE_BYTES`, `ORUX_REQUEST_BYTES`, `ORUX_RESPONSE_BYTES` and `ORUX_TOOL_BYTES` respectively. RPC `initialize` and HTTP capabilities expose effective `capacity` and `capacityCeilings`.

| Setting | Default bytes | Supported bytes | Applies to |
|---|---:|---:|---|
| context_bytes | 1048576 | 1024–4194304 | Each portable Context, managed checkpoint or assembled managed history |
| value_bytes | 262144 | 1024–1048576 | Each ordinary typed value |
| request_bytes | 131072 | 256–4194304 | Inference message and declaration budget per call |
| response_bytes | 2097152 | 1024–8388608 | Each provider HTTP body, including errors and streaming events |
| tool_bytes | 65536 | 1024–value_bytes | Returned tool JSON |

Omitting tool_bytes selects the smaller of 65536 and value_bytes. The registered tool argument limit is 8192 bytes. Context allows 1024 messages with up to 32 parts each. Text and image data share the Context budget. Count compact UTF-8 JSON including escaping, base64, property names and punctuation. An explicit schema maxLength counts Unicode scalars. A model token is a different unit.

An object or array whose schema contains Context can use up to `3 × context_bytes + value_bytes` in total. This accommodates the history, response messages and response text in a Custom result. Each Context still has its own limit. Ordinary fields and enclosing metadata share the ordinary value budget. Only the Context and its declared message and matching text projections get extra space. A result that cannot fit fails as a whole. No response space is automatically subtracted from a request. Leave room for assistant messages and tool results when choosing what the manager returns. Custom Agent checks the combined Context before acting on newly proposed calls and again after each result. Earlier settled effects remain recorded if a later append fails.

## Request and usage budgets

Leave the activity and model profile `contextBytes` unset to inherit `capacity.request_bytes`. An explicit limit on either narrows the deployment ceiling. A known provider byte limit can narrow it further. For example, with `request_bytes = 1048576`, an explicit 131072 still limits the request to 128 KiB. An omitted limit lets the request use up to 1 MiB. Instructions, serialized messages, tool names, descriptions, argument schemas and structured response schemas all count. Provider HTTP framing can differ.

| Token or call setting | Default | Scope |
|---|---:|---|
| `limits.max_calls` | 12 | Provider attempts across the root and all descendants |
| `limits.max_input_tokens` | unset | Cumulative input tokens across that tree |
| `limits.max_output_tokens` | unset | Cumulative output tokens across that tree |
| `limits.reuse_settled_reservations` | true | Return confirmed unused input and output reservations to the tree |
| Profile `inputCap` | unset | Optional input reservation and estimated admission ceiling per request |
| Profile `contextTokens` | unknown | Total model window, narrowed by known provider metadata |
| Profile `outputCap` or activity `maxOutputTokens` | Automatic | Requested output ceiling per attempt |

### Automatic output length

Clear **Maximum output tokens** under **Inference settings** to use Automatic. Orux omits the output parameter when the provider can choose the response length. The provider may choose a default below the model maximum.

![Inference settings shows Automatic, the context window and the model output maximum.](images/automatic.png)

Orux applies the lowest applicable limit before each call. These limits include the activity maximum, profile maximum, available context, model maximum and remaining execution budget. A protocol that requires a limit needs a known ceiling. Orux rejects the request when no ceiling exists.

Open **Model calls** on the execution page to see the effective limit. The API reports `outputLimitSource` for each new attempt. Without weekly policy, a provider default reserves zero output tokens. The reported output still includes the tokens the model used.

![Model calls reports Provider default for this execution.](images/model-calls.png)

An execution tree shares its budgets across all activities and child workflows. Orux reserves available output tokens in one database transaction. A pending request can reserve the entire remaining output budget. Set a smaller activity limit when other calls need part of that budget. Disabling reservation reuse keeps the full reservation after settlement.

### Model capabilities

Select **Discover models** in the editor to see available limits. Orux also checks the provider directory on first use. It caches successful results for ten minutes. A missing directory does not prevent inference. Orux treats missing limits as unknown.

Administrators can save a [models.dev catalogue](https://models.dev/api.json) as `models.dev.json` in the private server data directory. Orux reads the file at startup. It never sends workflow data to models.dev. The file must contain valid catalogue JSON and fit within 32 MiB.

Orux uses exact provider and model identifiers for catalogue lookups. Provider metadata takes precedence over cached values. Named connections with custom endpoints use only their own provider metadata. Orux never infers limits from a model name.

### Usage accounting

Orux estimates prompt tokens from text, declarations, calls and results, allowing for framing. It groups letters, digits, punctuation and indentation differently and counts Unicode scalars. This estimate can err in either direction. With known window metadata, the estimate plus reserved output must fit. Image token cost depends on the model. A window or explicit input cap rejects unknown image cost. Otherwise planning includes 1024 tokens per image and the provider may still reject the request.

Each attempt reserves the estimated input or explicit `inputCap` and any effective output ceiling. Estimates above an explicit cap fail before dispatch. The provider reports actual usage. A valid report above an estimate is charged in full. An overrun can take the tree past its budget and block further inference. Concurrent requests already admitted may still finish. For a stricter reservation policy, set a profile cap and disable reuse. No local estimate guarantees a provider's exact charge. A missing report, a report outside explicit caps or an interrupted request retains the reservation and blocks further dispatch on that tree. Cancellation alone releases no tokens.

## Managed conversation

![The Assistant inspector shows Discover models and the Conversation history checkbox.](images/assistant.png)

Enable **Conversation history** on Managed Agent to continue a conversation across executions in the same session, workflow revision and activity. Orux fits complete turns around the current request, including instructions, tools and reserved output. Older intermediate turns go first. The initial objective stays when space permits. The latest turn and governing messages stay together with any required tool calls and results. If these cannot fit, the request fails.

A request may use a subset of the checkpoint. The checkpoint itself drops old turns only when it would exceed `context_bytes`. A successful publication then retains the smaller conversation for future turns. Inspect occurrence provenance under `compaction` for omitted message count and before/after sizes. Historical run records remain intact. Custom activities use only the supplied Context and explicit manager.

## Deployment examples

A starting point for a small host with around 1 GiB of memory is one execution slot and the following settings.

```toml
[capacity]
context_bytes = 262144
value_bytes = 65536
request_bytes = 32768
response_bytes = 524288
tool_bytes = 16384
```

For a 4 GiB host, start with the defaults and one slot. For a development workstation needing repeated larger requests, consider the following explicit tree budget.

```toml
[limits]
max_input_tokens = 524288
reuse_settled_reservations = true
```

Measure memory before increasing concurrency. Separate sessions, parallel activities, retained outputs, native checkpoints, provider decoding and SQLite writes all add pressure. These examples do not certify hardware or bound aggregate memory.

## Output, failures and upgrades

Shell captures at most 32768 bytes per stream.
Brain Host and Sandbox mark a shortened capture and drain excess bytes until the process exits.
The command deadline and cancellation still apply. Ordinary environment commands stop on overflow. Above 1024 combined text units, a successful command result shows previews, `truncated: true` and an artifact ID. Assign `read_artifact` to read successive sections by ID and offset. Use workspace files for large data. A structured tool result is accepted intact or rejected. Optional evidence over 65536 bytes is marked truncated independently.

Invalid submissions are rejected. Ordinary in-workflow capacity failures follow operational continuations. A provider body exceeding its limit after dispatch can leave usage uncertain. Do not retry an operation automatically on that basis. The built-in OpenAI and Ollama adapters reject compressed response encodings and do not retry. Custom activities use the supplied Context. The [default brain manager](brain.md#manage-inference-context) permits deterministic removal of older complete exchanges under pressure.

No database reset is required. Changing capacity settings does not rewrite session revisions, execution pins or native checkpoints. Existing values can still be read under implementation ceilings. New submissions, child admissions, assignments, outputs and requests must fit the current policy. After a reduction, a Select Context activity can read an old value and return a smaller one. Passing the full old value to another workflow or republishing it can fail. Keep the old ceiling until such work has drained if a transformation is unavailable. Changing the deployment byte ceiling alone preserves profile identities. Already bound named calls retain their admitted ceiling subject to current restrictions. Explicit limits in older definitions keep their numeric meaning.

Automatic changes the execution policy revision and the identity of profiles that previously inherited an output limit. Finish active work before upgrading. Start a fresh session for incompatible agent checkpoints. Set explicit budgets of 65536 input tokens and 4096 output tokens to retain the previous cumulative limits. Existing explicit activity and profile limits still apply.
