# Change how the agent thinks

The [default brain](../src/Orux.Hosting/DefaultBrain.json) is a workflow.
The operator can change each step, use different models or replace the whole workflow.
A conversation identifies the reply destination. A working context identifies a subject.
Two conversations can share a context. One conversation can cover several subjects.

## Edit the strategies

1. Open **Brain**.
2. Expand **Workflow and recovery**.
3. Select **Open workflow designer**.
4. Select **Direct attention**.
5. Edit its instructions or model.
6. Select **Reflect and consolidate**.
7. Configure the model that evaluates earlier observations.
8. Publish the workflow.
9. [Review and activate the revision](operations.md#change-or-recover-the-brain).

![The editor shows the attention strategy and its model separately from reasoning and reflection.](images/brain-strategies.png)

The published revision stays inactive until an operator selects it.
Changing the brain preserves documents, working contexts, commitments and predictions.
The operator can still restore the previous working revision or the original default.

An upgrade preserves the installed workflow.
The operator API returns the current template through `brain/template` with empty parameters.
The template uses the model and provider from setup.
Review the design before saving it with `workflow/manage/save`. Preserve any local edits.
The installed default, active and previous revisions retain their previous recall behaviour.
New designs choose their own retrieval steps.

## Follow a decision

An empty inbox requires no model request.
The runtime admits one stimulus with its source, message, event ID, conversation, time and relevant operational records.
Orux supplies protected instructions to the reasoning activities.
The workflow decides which personal evidence to request.

The supplied workflow compares subjects when it has candidates.
A first message or an explicit route to another context can skip that comparison.
The catalogue compares terms across all active objectives and cues.
It supplies up to 32 candidates with recent access observations.
The attention model can recommend a new objective, a search or another context to consult.
The reasoning model receives the selected history and evidence.
It can request reflection on a different context before the current activation concludes.

For example, a release discussion can switch to a gardening question.
The workflow can select a new gardening context for the same conversation.
A later build notification in another conversation can resume the release context.
The agent answers in the conversation that supplied each message.

## Compose a different workflow

The coordinator accepts one string and returns one string.
The input contains a JSON stimulus. The result can be a plain reply or a disposition.
A stateless workflow can answer directly without selecting a context or writing working history.

**Agent records** takes a string and returns a string.
Set **method** in the activity configuration. Bind the request to a literal or an upstream result.
JSON requests and results use text encoding.
The runtime derives the current event and authority from the execution.
An ordinary submission cannot obtain access by copying a stimulus or session ID.
A synchronous callable can use the same facilities within the activation.
A delegated workflow has an independent lifetime and does not inherit this access.

| Method | Request and result |
| --- | --- |
| `contexts` | Lists active objectives, cues, revisions, recent accesses, sizes and outstanding responsibilities. |
| `catalogue` | Supplies a short comparison prompt or empty text when the default workflow can skip comparison. |
| `context-history` | Reads original turns by `contextId`. Use `after` for pagination and `archive` for retired generations. |
| `recall` | Accepts a selection object. Returns the stimulus with selected evidence and history. |
| `search` | Searches personal documents by `query`. Optional fields are `name`, `semantic` and `follow`. |
| `obligations` | Records an array of [intentions and expectations](commitments.md) before an action. |
| `history` | Reads `reflect` from a decision. Returns the original pending turns, summary, memories and obligations, or empty text. |
| `replace` | Commits a summary, reflection checkpoint and optional discoveries together. |
| `save` | Stores an array of discoveries. Returns the saved documents. |
| `learn` | Applies discoveries or an authorised [procedure revision](managed-publication.md) from a handled disposition. Returns the disposition for settlement. |

For deterministic selection, replace the attention model with a literal selection or a callable that produces one.

```json
{"contextId":"release","objective":"Verify the release","query":"compiler","turns":3,"consult":"build"}
```

Omit `consult` when the other context does not exist.
Consultation leaves the two histories separate.
Set `retain` to false to omit the current turn from working memory.
The inbox still records the outcome.
The configured history limit caps `turns`.
The selection can also specify a document type in `name` or disable `semantic` or `follow`.
The default search uses exact references, full text, related documents and available [embeddings](documents.md).
The result reports incomplete semantic coverage through `semanticComplete`.
A workflow can use `search` independently of automatic recall.

## Learn from experience

The following handled disposition creates a personal document type and its first record.

```json
{
  "disposition": "handled",
  "reply": "The import passed without the old library.",
  "learning": [{
    "name": "compatibility",
    "version": 1,
    "definition": {
      "name": "compatibility",
      "version": 1,
      "schema": {
        "type": "object",
        "properties": {"finding": {"type": "string"}},
        "required": ["finding"]
      },
      "index": {"exact": [], "semantic": ["finding"]}
    },
    "payload": {"finding": "The import passed without the old library."}
  }]
}
```

Omit the definition when adding more records of the same type.
Use `id` and `expectedRevision` to revise an agent-authored record.
Include the next definition version and a conforming payload to migrate it.
Use [document links](documents.md) to preserve supporting or contrary evidence.
A batch accepts up to eight discoveries within 16,384 characters.
Replaying an identical batch for one activation returns the same documents.
Each learned revision exposes up to 64 distinct source identifiers in `evidenceEvents`.
Earlier revisions preserve their own evidence.
The agent can keep guidance, skills or proposed brain revisions in these documents.
Saving guidance cannot grant permissions or activate a brain revision.

The operator retains control of operator notes and [approved beliefs](learning.md).
The agent can learn ordinary personal documents without operator review.
An integration can only recall handled turns from its own granted conversation.

## Reflect before reducing detail

A handled decision can include `"reflect":"release"`.
The default workflow reads the selected context's objective, revision, earlier cue and original unevaluated turns.
The reflection activity can compare evidence, record discoveries and decide what to retain.
Its output can look like this.

```json
{
  "contextId": "release",
  "expectedRevision": 4,
  "level": "condensed",
  "summary": "The import passed. Verify the ARM build before reporting.",
  "events": ["build-1", "build-2"],
  "learning": []
}
```

Use consecutive pending event IDs in processing order.
A partial page requires `reduced`. A later reflection can process the next page.
Use `condensed` or `retired` only after evaluating all remaining evidence.
A stale revision or an invalid discovery rolls back the whole replacement.
A summary cannot supply new independent evidence.
Retirement leaves obligations and original evidence available.
Reusing a retired identifier starts a fresh history.

Manual reduction and emergency reduction only change retained detail.
Neither operation advances the reflection checkpoint.
If the workflow leaves insufficient space, Orux reduces the oldest eligible context first.
An emergency retirement can leave unevaluated evidence in the archive.
Use `context-history` with `archive` for deliberate investigation.
The runtime enforces maximum storage, request budgets and execution permissions across strategies.
Shared coordination excludes interactive waits, inherited session history and direct environment access.
Use authorised delegation for independent work.
