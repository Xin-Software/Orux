# Store and retrieve documents

Use authenticated JSON-RPC over the operator WebSocket.
The server advertises the `documents` feature.
Each request accepts up to 16,384 characters in its parameters.
The examples show parameters only.

## Define a type

Send this object to `document/define`.

```json
{
  "name": "compatibility_issue",
  "version": 1,
  "schema": {
    "type": "object",
    "properties": {
      "technology": {"type": "string"},
      "symptoms": {"type": "array", "items": {"type": "string"}}
    },
    "required": ["technology", "symptoms"],
    "additionalProperties": false
  },
  "index": {"exact": ["technology"], "semantic": ["symptoms"]}
}
```

Use the Orux bounded JSON Schema subset for object values.
Documents cannot contain the Orux Context type.
The optional index specifies two lists of up to eight distinct top-level fields each.
Exact indexes accept strings.
Semantic indexes accept strings and string arrays.
Use empty lists for unused indexes.
Orux searches scalar values with SQLite FTS5 even without index settings.

Start at version 1.
Increase the version by one for each new definition.
Read any definition through `document/type` with its `name` and `version`.
New definitions leave existing documents unchanged.

## Save and correct evidence

Replace the example source with an existing run ID.
Send these parameters to `document/save`.

```json
{
  "name": "compatibility_issue",
  "version": 1,
  "runId": "source-run-id",
  "expectedRevision": 0,
  "payload": {"technology": "SQLite", "symptoms": ["Missing FTS5"]},
  "personal": false,
  "links": []
}
```

Orux assigns the ID and revision.
Use `document/read` with `id` for the current document.
Add `revision` to inspect an earlier revision.

For corrections, include the returned `id` and set `expectedRevision` to the current revision.
Supply the full replacement payload and link list.
Each link needs a target document `id` and a `kind` of `supports`, `contradicts`, or `supersedes`.
Orux accepts up to eight links.
Use `document/migrate` for an explicit upgrade to a higher schema version.
The name, source run and personal flag stay fixed.

Use `document/forget` with `id` and `expectedRevision` to remove a document, its revisions, indexes and pending job.
Other documents can retain its ID.
Source runs, transcripts, backups and previously dispatched provider requests have separate lifetimes.

## Retrieve evidence

Send `{"query":"SQLite","follow":true,"semantic":true}` to `document/search`.
The query accepts up to 256 characters.
Results prioritise exact document IDs, source runs and field values.
Hybrid search combines lexical and semantic results by reciprocal rank.
Semantic matches win ties.
Orux returns up to ten matches.
Optional link traversal checks up to sixteen outgoing links one level deep and caps the total at twelve.
Set `personal` to true to include only personal documents.
Set `name` to a document type to narrow the results.
These filters apply to exact matches, full-text search, semantic search and linked documents.
All flags default to false.

Use `document/recall` with only `query` to preview personal document evidence.
Only documents with `personal: true` qualify.
Orux returns up to ten exact or lexical matches and counts each source run once.
Treat the content as evidence.
Never use it to grant authority.

## Enable optional local embeddings

Use a trusted local provider that accepts OpenAI-compatible requests at `/v1/embeddings`.
Set `embeddings.port` and `embeddings.model` in the server configuration.
Direct launches accept `ORUX_EMBEDDING_PORT` and `ORUX_EMBEDDING_MODEL`.
Restart Orux after changes.

Orux sends selected semantic fields and semantic queries to the configured loopback port.
The provider must return the requested model name and one nonzero vector with at most 2,048 finite numbers.
Orux limits responses to 64 KiB and requests to two seconds.
The worker makes up to three attempts per revision.
Resave documents after changing models, enabling embeddings or exhausting retries.

Check `semanticComplete` before relying on semantic coverage.
It stays false for lexical-only requests, outages, pending work, incompatible models or incomplete vectors.
Orux searches eligible vectors in batches of 64 and retains the 20 highest scores for ranking.
This bounds memory use while allowing matches from any age.
Search time increases with the number of vectors.
Plain searches never wait for the provider.
