---
name: cylon-knowledge
description: "Use the Cylon knowledge endpoints for workspace-scoped retrieval, concept writes, impact queries, and review records."
---

# Use Cylon knowledge

Read the [shared HTTP protocol](../using-cylon/references/http.md) first.

Discover the API with [using-cylon](../using-cylon/SKILL.md#api-discovery).
Read the current OpenAPI document before using an API route or request body.

For a workspace-aware API, set `CYLON_WORKSPACE` from `cylon workspace` in the target worktree.
Send this ID on every knowledge request, including conditional writes and query-only POST requests.
The request examples below use that contract.
Check the running OpenAPI document when working with a legacy installation.

Semantic and hybrid searches require the configured local embedding service.
Workspace search uses local projections of referenced Git blobs.

## Retrieval requests

```sh
curl -i --silent --show-error -H "X-Cylon-Workspace: $CYLON_WORKSPACE" "$CYLON_URL/api/knowledge/documents?pageSize=50"
curl -i --silent --show-error -H "X-Cylon-Workspace: $CYLON_WORKSPACE" "$CYLON_URL/api/knowledge/search" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -d '{"text":"validation","mode":"keyword","pageSize":10}'
```

Document lists return `items`, `snapshot`, and `continuationToken`.
Search returns results, paging details, a snapshot, diagnostics, and a continuation token.
Each search result includes its reference, revision, sources, completeness, and warnings.
Diagnostics expose coverage and indexing warnings.
For another search page, keep the query and add the returned continuation token.
Snapshot changes can invalidate continuation tokens.
Restart retrieval when the server rejects an expired token.

Set `REFERENCE` to a returned reference.
Use URL encoding for references and tokens:

```sh
curl -i --silent --show-error -H "X-Cylon-Workspace: $CYLON_WORKSPACE" --get "$CYLON_URL/api/knowledge/documents/by-reference" \
  --data-urlencode "reference=$REFERENCE"
```

Detail responses contain the document fields, selected revision, completeness, and indexing state.
They also contain the content hash, timestamps, line bounds, and any range continuation token.
The ETag contains the selected revision.
Optional `revision`, `firstLine`, and `lastLine` parameters select history or a line range.
Range continuation tokens bind to one document and revision.

Document listing accepts `pathPrefix`, `sourcePath`, and `tag` filters.
The `sourcePath` and `tag` filters use exact matches and can be combined.
Source-path filters read source links and do not traverse graph relationships.

Query source impact when a source changes:

```sh
curl -i --silent --show-error -H "X-Cylon-Workspace: $CYLON_WORKSPACE" "$CYLON_URL/api/knowledge/relationships/source-impact" \
  -H "Origin: $CYLON_URL" -H 'Content-Type: application/json' \
  -d '{"sourceReference":"source:src/Validator.cs","maxDepth":1}'
```

Replace the example with an actual namespaced source reference.
The result contains direct evidence, downstream candidates, depth, snapshot, and completeness.
Direct evidence comes from source links; downstream candidates follow explicit relationship edges.
The query does not use `derived_from` edges.
Inspect evidence paths and completeness flags.

## Concept writes

Knowledge bundle import and export routes do not exist.
Workspace bootstrap reads referenced, committed UTF-8 blobs from Git.
The API does not fetch remote source URLs.
Markdown links, footnotes, and nested paths do not create graph edges on concept writes.
Existing graph edges remain readable.
Moves archive existing incident edges and update current edge references.

| Operation | JSON body |
|---|---|
| `POST /api/knowledge/concepts` | `{"reference":"concept:guidelines/validation","markdown":"Reject invalid input.","title":"Validation","description":"","type":"guidance","tags":[],"sources":[],"relationships":[{"targetId":"<existing-concept-id>","relation":"supports"}],"lifecycle":"draft","attribution":{"kind":"agent"}}` |
| `PUT /api/knowledge/concepts/{id}` | `{"markdown":"Reject invalid input before storage.","title":"Validation","description":"","type":"guidance","tags":[],"sources":[],"lifecycle":"draft","attribution":{"kind":"agent"}}` |
| `POST /api/knowledge/concepts/{id}/move` | `{"newReference":"concept:guidelines/input-validation","attribution":{"kind":"agent"}}` |
| `POST /api/knowledge/concepts/{id}/relationships` | `{"targetId":"<concept-id>","relation":"supports","attribution":{"kind":"agent"}}` |
| `DELETE /api/knowledge/concepts/{id}/relationships?targetId=<concept-id>&relation=supports` | `{"attribution":{"kind":"agent"}}` |

Creation and relationship additions return 201.
Updates and moves return 200.
Relationship removals return 204.
Concept create, update, and move responses return `id`, `reference`, `revision`, and `contentHash`.
Relationship additions return the persisted edge in the relationship query format.
The response includes the edge ID, endpoint references, relation, origin, and evidence.
Each successful write returns its quoted revision in `ETag`.
Updates, moves, and relationship mutations require the current quoted ETag in `If-Match`.
Relationship mutations return the new source revision in `ETag`.
Missing `If-Match` returns 428; stale revisions return 412 with code `stale_knowledge_revision`.
Creation accepts an optional `relationships` list of `{targetId, relation}` pairs.
Each target must be an existing concept; duplicate pairs and self-links reject the whole create.
An unknown target, malformed pair, duplicate pair, or self-link returns 400 without storing the concept.
Creation stores the concept and its explicit edges atomically at revision one.
Replace the target placeholder with an existing concept GUID.
Relationship additions return 400 for invalid links, 404 for missing concepts, and 409 for duplicate edges.
Relationship removals return 400 for invalid requests and 404 for missing concepts or edges.
Lifecycle values are `draft`, `stable`, and `deprecated`.
Moves preserve the old reference as an alias.
Relationship mutations advance only the source concept revision and preserve edge history.
Concept PUT does not change relationships.


## Knowledge reviews

Use `GET /api/knowledge/reviews/queue` to list candidates in queue order.
Set `pageSize` up to 200 and pass the returned `continuationToken` on later pages.
Keep the query unchanged as you page.
Restart if a corpus change invalidates a token.
The queue places never-reviewed concepts first, then outdated or unresolved reviews, then older completed reviews.

Use `POST /api/knowledge/concepts/{id}/reviews` to record a review.
Send root attribution and the current quoted concept revision as `If-Match`.
Use the final revision after any concept correction.
Re-read the concept before you retry a stale write.
The request contains `outcome`, `summary`, and `findings`.
Outcomes are `accurate`, `updated`, and `needsFollowUp`.
Finding assessments are `supported`, `corrected`, and `uncertain`.
Check the OpenAPI schema for the request fields.
Verify that the response records the expected revision and outcome.
The write leaves concept content and revision unchanged.
A later concept edit makes its prior review outdated.

## Knowledge events

Commit the change in its registered worktree.
The pre-commit hook exports pending events to `knowledge-events/`.
The post-commit hook acknowledges only committed events.
After a merge, check the hook output for unresolved leaves.
Inspect each version before selecting a resolution.
Run `cylon knowledge resolve <chosen-leaf> <other-leaf>...` with all reported leaves.
Commit the resolution event.
Keep review records and generated indexes local.
