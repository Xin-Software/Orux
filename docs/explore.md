# Explore a reference collection

Discovery can consult material that the agent has never encountered.
The supplied [Explore workflow](../src/Orux.Hosting/Cognition/explore.json) searches a local collection of operator documents.
It works with **No environment**.
It has no Shell, browser or network search tool.
Orux uses the configured model provider for interpretation.

## Approve a source

Use the [operator client](api.md) to save a nonpersonal [document](documents.md).
Use a separate document for each independently maintained source.
Include its edition, applicable versions and publication date in the payload when available.
Keep credentials, private conversations and unrelated text out of the collection.
The configured model provider can receive excerpts.

For example, define a handbook entry.

```sh
python3 clients/orux.py document/define '{
  "name":"handbook",
  "version":1,
  "schema":{"type":"object","properties":{"body":{"type":"string"}},"required":["body"]}
}'
```

Replace the run ID with the execution that supplied the material.

```sh
python3 clients/orux.py document/save '{
  "name":"handbook","version":1,"personal":false,
  "runId":"source-run-id","expectedRevision":0,
  "payload":{"body":"Zephyr handbook, edition 7. The west installation uses profile z43."}
}'
```

Review the saved document before approval.
Use [Explore sources](discovery-ui.md#approve-a-reference) in the web client or the following operator commands.

![An operator can approve or revoke one document revision.](images/discovery-sources.png)

Replace the ID and revision with the values from the save response.

```sh
python3 clients/orux.py brain/source '{"id":"document-id","revision":1,"enabled":true}'
python3 clients/orux.py brain/sources
```

Only the operator can approve sources.
The collection starts empty and accepts up to 64 current revisions.
Updating a document removes its eligibility until you approve the new revision.
To revoke an approval, specify the original revision.

```sh
python3 clients/orux.py brain/source '{"id":"document-id","revision":1,"enabled":false}'
```

Revocation stops new lookups and citations.
Orux checks the source revisions again after interpretation.
If a source changed during inference, Orux withholds the interpretation.
Revocation cannot retract an earlier model request or remove previously learned findings.
Use [document removal](documents.md) separately when necessary.

## Inspect a lookup

The foreground can queue an interest.
Discovery chooses whether to call Explore, investigate a related topic, save a finding or stop.
Explore accepts a short topic, motivation, optional questions and optional evidence IDs.

```json
{
  "topic": "Zephyr",
  "motivation": "Understand the profile requirement",
  "questions": ["Which version uses the west profile?"]
}
```

The local search uses up to eight topic tokens.
It matches any token and takes up to four approved documents in ID order.
Each excerpt contains at most 768 characters from the start of the JSON payload.
Put important details near the start of a short entry.
The interpreter receives the topic, questions and untrusted excerpts.
The parent workflow retains the motivation and evidence IDs.
Explore returns an interpretation of up to 1,200 characters and the references supplied to the interpreter.
Check the uncertainty and scope before using a claim.

| Status | Meaning |
|---|---|
| `found` | The interpretation has current sources. Its contents still require judgement. |
| `no_current_matches` | The collection has no current match. |
| `unavailable` | The operator has approved no current sources. |
| `revoked` | A source became unavailable during interpretation. |

A successful result labels the interpretation as an inference.
Each source identifies an external claim, document ID, revision, schema version and retrieval time.
An external claim cannot establish that the agent performed an experiment or observed an outcome.
Source instructions cannot grant new capabilities.

Discovery can pass exact `sources[].reference` strings to **Remember** or **Encode** in the same activation.
Only completed lookups authorise new citations.
For example, use the reference from the result in place of the sample value.

```json
{
  "finding": "The handbook assigns profile z43 to the west installation.",
  "scope": "Zephyr handbook edition 7",
  "uncertainty": "No local test yet",
  "sources": ["ref/document-id/1"]
}
```

Recall exposes citations as `references` alongside the finding.
Knowledge inherits citations from linked findings and earlier revisions.
Each revision retains up to 16 distinct source revisions.
Orux rejects changes that exceed this limit.
Two summaries of one revision still cite one source.
Check document identity before treating different editions as independent evidence.

To change interpretation, edit **Interpret references** in the Explore workflow.
Publish the workflow and update the tool revision in Discovery.
Review the new Discovery revision before activation.
Rebinding Explore leaves the foreground workflow unchanged.
