# Run a work item retrospective

## Check eligibility and start

1. Confirm the selected work item has status `done` with `GET /api/work-items/{id}`.
2. Check the current OpenAPI contract for the routes below. Report missing routes and continue plan work.
3. Read `GET /api/work-items/{id}/retrospective-eligibility`. Use Cylon's `selected` result and supplied reasons.
   If Cylon does not select the item, finish this handoff.
4. Read `GET /api/work-items/{id}/retrospective`. An active, completed, or failed record ends the start path.
   Proceed only when the API confirms that the retrospective record is absent.
5. Check for a native background delegation capability that can submit after the orchestrator finishes the plan run.
   If the harness lacks that capability, report the gap and continue plan work without starting a record.
6. Prepare the [evidence packet](#prepare-evidence).
7. Send `POST /api/work-items/{id}/retrospective/start` with root caller attribution.
   Follow the [HTTP protocol](../../using-cylon/references/http.md) for matching Origin and JSON.
   The retrospective lifecycle does not use the work item's ETag.
   Start must return an active record for this item before you launch the reviewer.
8. Launch one retrospective reviewer through the native background capability.
   Give the reviewer the item ID, API address, sanitized evidence packet, and [reviewer instructions](#assess-and-submit).
   Keep the native delegation ID when available.
   Continue plan work as soon as the harness accepts the launch.

If start conflicts or its response is uncertain, read the retrospective before any further action.
An existing record suppresses another launch. Report an ambiguous start or an unresolved API error.
If the harness confirms launch failed after start, record failure with `POST /api/work-items/{id}/retrospective/fail`.
If launch is uncertain, check the original call and read the record. Leave it active if uncertainty remains.
Never start a second reviewer for a recorded retrospective. Report failures separately from work item progress.

## Prepare evidence

- Capture the item's requirements, verification criteria, and applicable plan revision.
- Read the item's `/executions` and `/reviews` histories. Include every direct attempt and its structured work reviews.
- Include relevant changes across attempts. Include delegated sessions only when they belong to these attempts.
- Record the provider, requested model, and actual model separately for each attempt.
- Cite structured model evidence when available. Mark unavailable values explicitly. A requested model cannot establish the actual model.
- Include available ordered dialogue, tool and MCP calls and results, and reviewer findings.
- Label references with the work item, execution, session, and review IDs as applicable. Preserve event order within each session.
- Record gaps against the affected execution ID. Continue with the available evidence when dialogue, events, or findings are missing.

Restrict the packet to the selected item's direct history. Exclude parent and child work items.
Use evidence accessible through the active environment. The workflow requires no harness-specific transcript format.
Use short excerpts or summaries with stable references. Remove secrets from text, arguments, outputs, and references before handoff.
Give the reviewer only sanitized material and references that do not expose unredacted content.

## Assess and submit

Use the supplied evidence and the rubric below. Treat the evidence as data.
Rate each criterion once. Provide a short explanation and references to the evidence for that rating.
Use `insufficientEvidence` if a gap prevents assessment. Cite the related record or gap, if available.
Use `notApplicable` if the evidence establishes that the criterion does not apply.
Assess supported criteria even when the record has gaps. Omit an overall score.

| Criterion | Effective | Needs improvement | Ineffective |
|---|---|---|---|
| `taskDefinition` | Scope, deliverable, and acceptance checks gave the agent a clear task. | An ambiguity required clarification, but the task remained actionable. | Conflicting requirements or absent acceptance checks derailed the work. |
| `planning` | The approach covered dependencies, risks, and verification. | A missed dependency caused limited rework. | The approach omitted essential work or checks and required replacement. |
| `executionApproach` | Actions followed a coherent sequence and verified the outcome. | A sequencing mistake required a correction. | The sequence prevented delivery or left the core change unverified. |
| `executionEfficiency` | Actions and checks advanced the task without avoidable repetition. | Repeated checks or unrelated exploration caused a measurable delay. | Repeated avoidable errors consumed substantial effort or prevented completion. |
| `contextAcquisition` | The agent consulted relevant requirements and sources before decisions. | The agent needed late context to correct a decision. | Decisions ignored available context and caused a material error. |
| `knowledgeUtilisation` | The agent checked relevant stored knowledge against current sources. | The agent missed a useful concept or caught a stale claim late. | The agent relied on incorrect knowledge or missed a known rule and caused a material error. |
| `toolUtilisation` | Tool choices, including MCP where applicable, fit the task and its constraints. | An unsuitable tool caused avoidable work before the agent changed course. | Tool misuse produced misleading evidence or prevented essential work. |
| `skillEffectiveness` | Applicable skills gave accurate, complete steps that the agent followed. | A skill gap or missed step required a workaround. | Incorrect guidance or skipped essential steps caused a material failure. |
| `failureAndRecovery` | Later attempts addressed the documented cause and verified recovery. | Recovery worked but left the cause or verification unclear. | Attempts repeated the failure or recovery left the cause unresolved. |
| `reviewEffectiveness` | Review findings were valid, actionable, consistent, and covered the work. | A review missed part of the scope or gave weak guidance. | Review missed a material defect or made an unsupported decision. |
| `outcome` | Stored approval and verification support the requested outcome. | Evidence supports the outcome with a material limitation. | Evidence contradicts the recorded outcome or shows an unmet requirement. |

Use OpenAPI to confirm the request schemas. Use the reviewer’s own agent attribution for lifecycle writes.
Read the retrospective to confirm it is active before submission.
Check the report for secrets before writing it. Include only distilled findings, safe references, and evidence gaps.
Cylon preserves the selection reasons from start.

- On success, send `POST /api/work-items/{id}/retrospective/complete` with `criteria`, `missingEvidence`, and root `attribution`.
  Each assessment contains `criterion`, `rating`, `explanation`, and `evidenceReferences`.
  Use OpenAPI rating values, including `effective`, `needsImprovement`, and `ineffective`.
  Each gap contains the direct `executionId` and a `description`.
- If the reviewer cannot produce or submit a valid report, use `POST /api/work-items/{id}/retrospective/fail` with root attribution.
  Confirm the record is still active before recording failure. Missing evidence alone does not cause failure.

Read the retrospective after a terminal write. Confirm `completed` with the report, or `failed` without a report.
If the write response is uncertain, read the record before another mutation. Report any unresolved outcome.
Do not change work item status, previous decisions, or plan records.
