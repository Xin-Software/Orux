# Capacity boundaries

[Server settings and effective defaults](../capacity.md) are part of the public contract. The host validates a single process policy at startup. Run separate processes for deployments with different settings. Capacity is a current admission constraint. The existing cumulative execution limits and resource grants remain pinned.

## Ownership and validation

| Boundary | Decision and failure |
|---|---|
| Hosting | Bound HTTP bodies before parsing. Assemble RPC messages incrementally up to the body ceiling, then apply method limits. Allow 128 KiB beyond a typed envelope for submission and response framing. Oversized frames can close the socket. Extra whitespace consumes transport bytes. |
| ValueSchema | Count compact JSON with System.Text.Json's normal escaping through a counting stream. Avoid constructing a UTF-16 copy just to measure. Apply the envelope allowance only where a resolved schema contains Context. Check nested Context independently. A string's scalar constraint is separate. |
| ContextContract | Check serialized size, shape, roles, part discriminators, IDs, duplicate fields, images and call/result ordering. Only a request requires a nonempty history with no outstanding calls. Unschematized data retains 64 properties, 256 array elements and depth 12. Schema complexity remains bounded separately. |
| Runtime | Reads and receipt integrity checks use implementation ceilings. Apply the current policy to new submissions, child admission, typed answers, assignments, working Context writes and new activity outputs. A selected portion of an old value can pass even when a new copy of the entire value cannot. Capacity errors use functional propagation. Invalid native identities and unconfirmed effects retain the existing fault and uncertainty paths. |
| Native and session storage | Elsa retains slots, activity state and operation receipts. Orux retains admission, immutable session revisions, baselines, invocation records and terminal projections. No new value store or migration. Check a managed checkpoint before wrapping it with binding metadata. Its escaped storage size can be larger. Session reconciliation and revision reclamation do not re-admit restored snapshots. |
| Inference | Apply byte and token checks after any context manager. Count the logical SDK request, including structured output and tools. Discovery can supply model IDs without trustworthy limits. Profiles can narrow the window. An estimated reservation is independent of a provider's measured usage. Record request sizes and byte rejections without IDs or message contents as dimensions. |
| Tools and evidence | Check returned JSON intact. Shell limits each output stream separately. Text artifacts expire after 24 hours with limits of 128 KiB each, 512 KiB per tree and 4 MiB globally. Evidence checks its own 64 KiB limit before redaction work and again after redaction. Previews stop growing at 8192 UTF-16 units. |
| Inspection | Bound result pages by aggregate stored bytes before materializing results. Always permit one historical row. Polling reads revision and state only. Transcript and list summaries can omit large data without modifying authoritative values. |

Ordinary typed values previously encountered byte and UTF-16 length gates at different stages. Do not add checks on the length of JSON strings to callable or activity plumbing. Explicit authoring limits still apply to convenience prompts, instructions and legacy file operations. For large payloads use typed submissions. Compact serialized values can expand when nested as strings in a provider payload, bookmark, checkpoint or child receipt. No bound here constitutes a per-tree memory limit.

## Provider boundary

The built-in OpenAI-compatible adapters use the SDK's HTTP transport with retries disabled. ProviderTransport rejects excess Content-Length, refuses non-identity encodings and limits actual reads to the budget plus one overflow byte. The same handler sees successful, error and event-stream bodies. Streaming additionally bounds decoded update content and the update count (16384). It does not buffer an entire event stream before delivery. A response cut short before trustworthy usage settlement remains uncertain. An accepted, settled response that overflows working Context instead produces operational failure before any of its calls run.

The logical request estimate does not reproduce provider wire framing or tokenization. The response bound limits bytes delivered to the SDK, not decoded object graphs, transport buffers or third-party adapters that bypass the supplied client. Model directory responses use a separate 512 KiB buffer and ten-minute cache. No automatic re-request follows a capacity rejection.

## Inference planning and settlement

The installed Microsoft.Extensions.AI chat contract reports usage on responses. Neither adapter maps arbitrary endpoint model IDs to verified local vocabularies or framing. Microsoft.ML.Tokenizers would require a matching vocabulary and template. No tokenizer data or network discovery is needed at admission. An adapter with known byte or token limits can narrow the policy through InferenceCapabilities.

RequestCost measures each serialized SDK message and array punctuation, plus logical declaration and instruction bytes. The fallback counts groups of up to five ASCII letters, three digits or two punctuation characters. It folds one separator into the following word, groups remaining indentation by eight and counts other Unicode scalars as one or two. It adds 48 for request framing and eight per message or tool declaration. An image without model metadata uses a planning allowance of 1024. Explicit input caps and model windows reject unknown image cost. Treat all of these as estimates. Trace tags orux.input.estimated, orux.input.reserved and orux.input.reported distinguish the three quantities.

SQLite admits attempts under the existing writer transaction across the root and its descendants. Outstanding reservations retain both caps. Confirmed reports can refund unused capacity. With refunds disabled, charge the larger of actual and reserved input. A valid underestimate settles once and can exhaust the remaining budget. Explicit cap breaches, missing usage and invalid detail counts retain uncertainty. A confirmed report cannot retroactively prevent parallel requests already sent. Usage totals retain original reservations for inspection.

Managed Agent reads only its workflow, revision and activity checkpoint. The transcript page size is a presentation limit. Neither inference activity reads historical run rows. Select complete turns at each request after adding tool and schema costs. Ordinary agents keep governing messages, the latest user turn and its tool exchanges.
A brain activation can fill a window within one turn.
Orux preserves its objective and newest tool batch. It can omit older complete call and result batches.
An unmatched result or incomplete batch stops further reduction. The receipts remain subject to their retention policy. Request omissions leave the SDK checkpoint untouched. On checkpoint overflow use the SDK history provider and binary search the same turn boundaries against actual serialized session bytes. The serialized SDK state has different framing from a request. Only the selected checkpoint proceeds to the existing session transaction. Occurrence compaction describes the most recent omission.

The typed envelope ceiling is a fixed aggregate bound even for arrays of Context. New values above the ordinary limit separately account for actual Context nodes, declared portable message arrays and matching text projections. All other fields and metadata share the general value allowance. Restoration retains the existing safety envelope.

### Provider rejection

Local validation and cancellation before reservation do not consume a provider attempt.
After dispatch, an HTTP error can identify a failure reason without proving zero usage.
The shared OpenAI-compatible transport accepts different endpoints.
No common rejection receipt guarantees that execution never started.
Keep reservations when usage lacks trustworthy confirmation.
A partial completion with valid usage settles before Orux reports incomplete output.
Estimated token counts cannot enforce exact financial limits.
