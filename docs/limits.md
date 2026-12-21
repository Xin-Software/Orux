# Effective limits

Use this catalogue with the [capacity settings](capacity.md) and [accounting contract](resources.md).
The linked validators define the supported values.
A smaller downstream limit can stop work before a larger configured limit takes effect.
For example, more tokens cannot expand a typed workflow definition.

## Execution and spending

[Host policy](../src/Orux.Hosting/HostApplication.cs) loads the complete `ORUX_LIMITS` file when present.
Otherwise it uses the Limits section from [server configuration](../src/Orux.Hosting/Admin/ServerConfiguration.cs).
An explicit file replaces section values. Include all required restrictions in that file.
[ExecutionLimits](../src/Orux.Core/Limits.cs) validates effective counts. The [schema](../examples/limits.schema.json) documents the file.
Use positive integers unless the table states otherwise. Omit `weekly` to keep legacy limits. See [weekly budgets](weekly.md).

| Setting and enforcement | Default and range | Scope, exhaustion and reason |
|---|---|---|
| [Weekly model policy](../src/Orux.Core/WeeklyBudget.cs) | Off. Zero to 10¹² combined tokens or zero to £1,000,000. One to 128 model bindings. | One installation shares the allowance. [Reservations](../src/Orux.Persistence.Sqlite/WeeklyAccounting.cs) bind the admission period. Missing bounds prevent strict admission. |
| [Calls](../src/Orux.Persistence.Sqlite/Usage.cs) | 12 within 1–64. Weekly 4096 within 1–4096. | Each provider attempt consumes tree capacity. Retries count. Refuse the next reservation at exhaustion. |
| [Tools](../src/Orux.Persistence.Sqlite/LocalTools.cs) | 8 within 1–64. Weekly 4096 within 1–4096. | Count admissions across registered tools and callable children. The final brain request explains exhausted capacity and omits tools. |
| [Activities](../src/Orux.Persistence.Sqlite/Observability.cs) | 128 within 1–512. Weekly 65536 within 1–65536. | Count activations across the tree, including resumptions. Stop runaway execution even without inference. |
| [Run and provider deadlines](../src/Orux.Core/Limits.cs) | 3600 within 1–86400 seconds per run. 30 within 1–120 seconds per provider request. | Keep wall-clock cancellation independent of token cost. An interrupted dispatch can remain uncertain. |
| [Cumulative input and output](../src/Orux.Persistence.Sqlite/Usage.cs) | Each optional, 1–2147483647 tokens. Reuse confirmed unused reservations by default. | Tree-wide operator ceilings. The runtime can lower output or reject admission. The weekly allowance applies independently. |
| [Child invocation limits](../src/Orux.Core/WorkflowInvocation.cs) | Depth 4 within 1–16. Total 32 within 1–256. Weekly default total 256. Outstanding 8 up to total. Batch 8 up to 32 and outstanding. | [Admission](../src/Orux.Persistence.Sqlite/WorkflowInvocations.cs) checks descendants and batches independently. A rejected batch rolls back. Preserve explicit invocation policy files, including their defaults. |
| [Agent framework](../src/Orux.AI.Module/ModelRequest.cs) | Microsoft.Extensions.AI 11.0.1 defaults to 40 iterations per local invocation loop. Weekly uses the effective call limit plus one. | A new workflow turn can restart the framework counter. The durable call ledger still spans turns and descendants. |
| [Repeated failures](../src/Orux.AI.Module/ToolPressure.cs) | Weekly mode checks four consecutive matching single-call failures in available managed history. | Operating allowances warn and keep tools available. Strict-only policies stop offering tools for this decision. Compare arguments, exit status and output without elapsed time. Changed output or reduced history can prevent detection. |
| [Storage and concurrency](../src/Orux.Hosting/Admin/Administration.cs) | Database 512 MiB within 1–16384. Execution slots 1 within 1–8. Workflow cache 16 within 1–256. | Reject writes on storage exhaustion. [Execution](../src/Orux.Elsa/Execution.cs) reserves foreground scheduling capacity. A single-slot installation adds one restricted Discovery worker. |
| [Run capacity](../src/Orux.Persistence.Sqlite/RunLifecycle.cs) | Fixed 256 open runs and 10000 stored runs. | Admission refuses excess work. Preserve recovery records. A larger weekly budget cannot release stored runs. |

The weekly counts replace only omitted defaults. Explicit counts continue to bind.
These large emergency ceilings bound malfunctioning or zero-cost tools even with incorrect provider usage.
They do not reserve spending. No percentage belongs exclusively to either layer.
Finish active work before adopting different execution ceilings. An incompatible policy can require a fresh session.
[Policy revisions](../src/Orux.Core/Catalog.cs) exclude weekly allowances and rates. Changing those alone preserves the execution policy digest.
Restore the earlier file and restart to roll back. Preserve historical charges and uncertain work.

## Requests, clients and data

| Boundary and source | Default and range | Effect and disposition |
|---|---|---|
| [Model profiles](../src/Orux.AI.Module/Models.cs) | Optional file up to 16 KiB. At most 16 profiles, each authorising 1–32 workflows. Input cap 512–1048576 tokens when set. | Invalid settings prevent loading. The model window must exceed the configured output cap. Keep provider restrictions independent of the workflow. |
| [Automatic output](../src/Orux.AI.Module/Inference.cs) | No fixed output count. Activity and profile overrides accept 1–2147483647 tokens. | Use the lowest applicable model, context, operator and budget bound. A required maximum without a usable bound prevents dispatch. Estimated bytes cannot prove billed tokens. |
| [Designer](../clients/web/static/editor.mjs) and [graph validation](../src/Orux.Core/WorkflowValidation.cs) | 1–64 blocks, 8192 instruction characters, 16 skills, 16 provider options. [Definition](../src/Orux.Core/WorkflowDesign.cs) up to 32 KiB. | Import checks raw file bytes. Publication checks the workflow representation. Large schemas and prompts compete with graph data. Keep these independent of call counts. |
| [Typed schemas](../src/Orux.Core/ValueSchema.cs) | 128 KiB, depth 12, 256 nodes, 64 properties. Arrays default to 256 items with an explicit maximum of 1024. | Reject excessive complexity or invalid values. An embedded schema must also fit the smaller workflow definition. |
| [Context and request](../src/Orux.Core/Capacity.cs) | Context 1 MiB within 1 KiB–4 MiB. Request 128 KiB within 256 bytes–4 MiB. Typed value 256 KiB within 1 KiB–1 MiB. | A profile or activity can narrow the request. Include tool declarations and message overhead. Reduce working history or decline before dispatch. |
| [Transport](../clients/web/main.go) | Web body 14 MiB, headers 32 KiB. Server envelope allows three contexts plus one value and 128 KiB framing. | Web admission does not establish workflow validity. Keep transport limits independent of model settings. |
| [Response and tools](../src/Orux.Core/Capacity.cs) | Response 2 MiB within 1 KiB–8 MiB. Tool output defaults to the smaller of 64 KiB and value capacity. Range 1 KiB to value capacity. | Reject oversized provider bodies and structured tool results. Registered tool arguments remain limited to 8192 bytes. Larger model outputs cannot bypass this boundary. |
| [Brain messages](../src/Orux.Hosting/BrainApi.cs) | 8192 characters, or 2048 with operator retention. Role instructions 2048 characters. [Disposition](../src/Orux.Core/BrainDisposition.cs) 32768 characters. | Reject oversized messages or dispositions. A larger generation ceiling cannot expand the settlement contract. |
| [Brain Shell](../src/Orux.Tools/MxcExecution.cs) | 32768 bytes per stream, 30 seconds. [Observation](../src/Orux.Tools/ProcessObservation.cs) previews 512 characters per stream above 1024 combined. | Drain excess output. Mark the retained prefix and preserve the real exit status. Ordinary environment commands retain their overflow failure and 1–600 second timeout policy. |
| [Artifacts](../src/Orux.Persistence.Sqlite/ToolArtifacts.cs) | 128 KiB per artifact, 512 KiB per root, 4 MiB total. Expiry 24 hours. | Reject excess storage. A completed process can still have an unavailable artifact. Separate files from observations. |
| [Evidence](../src/Orux.Persistence.Sqlite/EvidenceCapture.cs) | Optional, 64 KiB per captured record. | Report truncation independently of the actual effect. Avoid unbounded transcript storage. |

## Attention and background work

| Boundary and source | Default and range | Effect and disposition |
|---|---|---|
| [Working contexts](../src/Orux.Persistence.Sqlite/BrainAttention.cs) | Zero uses bytes alone. An optional count accepts 1–2147483647. Detail 1 MiB within 4096–16777216 bytes. | Defer retained work when capacity runs out. The workflow chooses compaction or retirement. |
| [Recall](../src/Orux.Hosting/BrainApi.cs) | History 6 within 0–2147483647, subject to request bytes. Recall 3 within 0–8. [Personal retrieval](../src/Orux.Persistence.Sqlite/DocumentRecall.cs) considers 20 lexical candidates and up to 10 documents. | Selection controls relevance. [Vector retrieval](../src/Orux.Persistence.Sqlite/DocumentVectors.cs) scans pages of 64 and retains the best 20 matches. A page never defines the age horizon. |
| [History](../src/Orux.Persistence.Sqlite/ContextHistory.cs) and [learning](../src/Orux.Persistence.Sqlite/LearningChanges.cs) | Up to 32 events per checkpoint. Retain the latest 64 distinct event references per learned revision. | Advance only over consecutive evidence. Earlier references can leave the current revision. Consult historical revisions and original records. |
| [Discovery](../src/Orux.Persistence.Sqlite/DiscoveryControl.cs) | Initially paused. Throttle 24 requests per rolling hour, 0–1000 or explicitly disabled. Status pages contain 32 items. | Zero prevents inference. A pause stops new claims. Page with offsets. Hourly capacity and shared weekly policy apply together. |
| [Queue](../src/Orux.Persistence.Sqlite/DiscoveryQueue.cs) | 256 ready items before durable backlog. One concurrent claim. One related interest per primary opportunity. | Keep unresolved effects separate. Reconcile ready work incrementally. Storage remains the physical ceiling. |
| [Recovery](../src/Orux.Persistence.Sqlite/DiscoveryDelivery.cs) | Three failed attempts. Retry delays of 30 and 60 seconds. Interest expiry after seven days. | Continuations and capacity waits retain progress. Investigate uncertain effects. Expiry cannot dismiss independent obligations. |
| [Orientation](../src/Orux.Persistence.Sqlite/DiscoveryEvidence.cs) | Up to 512 characters each for source and reply. Three related excerpts of 256 each. Up to eight progress records. | Keep prompts bounded. Use authorised evidence references for detail. A shortened cue cannot prove absence. |
| [Explore](../src/Orux.Persistence.Sqlite/ReferenceCollection.cs) | 64 approved revisions. Up to eight terms. Topic 128 characters. Request 2048 characters. Four ranked results per page, 768 characters each. Interpretation 1200 characters. | Follow the offset for more matches. Approval applies to the exact revision. Recheck access before releasing claims. |
| [Reporting](../src/Orux.Persistence.Sqlite/BrainResources.cs) | Four executions per page. Initial 64 attempts per execution. | Follow both cursors. Sum unique execution charges. Each pressure gauge describes a shared tree. Never sum those gauges. |

## Pressure checks

[Development checks](../tests/execution_pressure.py) exercise 15 real commands over 16 requests.
Both Linux profiles generate 70000 bytes per stream and return exit status 7.
The legacy eight-tool control ends with one tool-free response.
An unchanged failing command stops after four attempts under weekly policy.
The iteration control runs 65 commands using a simulator with a 65536-token window.
A smaller simulator window can stop this task before the framework count.

The [historical evaluation](../tests/delayed_learning.py) uses 768 completion tokens and low reasoning.
This fixture does not set production Automatic. Compare one effective restriction at a time.
Inspect `brain/resources` and `usage.pressure` for current ceilings, remaining counts and the last provider finish reason.
A proposal can fail before admission. A successful admission cannot establish the result.
Consult the execution receipt before retrying an action.

`lastProposal` stores the latest attempt ID, activity, proposal count and up to 32 recognised tool names.
It excludes arguments. An unknown tool name appears as `unknown`.
`lastAdmission` identifies an admitted tool. It can belong to an earlier attempt.
For example, two simultaneous callable proposals can exceed a remaining allowance of one.
The server rejects the batch together. It records `tool_limit` and leaves one admission available.
`failedActivity` identifies the last faulted activity when available.
Older runs without limit snapshots show null ceilings and remaining counts.
A pre-dispatch context refusal includes the limit, requested estimate and units in `refusal`.
A rejection creates no provider attempt. The latest provider finish can describe an earlier successful request.
The [weekly tests](../tests/weekly.py) also check a stalled native loop without inference.
An explicit activity cap terminates it. An operator can cancel it before that cap.
