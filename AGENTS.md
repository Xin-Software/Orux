# Agent instructions

These instructions apply to implementation agents in this repository.

## Authoritative sources

1. Source code is the implementation authority.
2. `docs/` documents supported public behavior.
3. The Orux Cylon knowledge base records durable internal architecture and invariants. Start at `concept:engineering/overview`.
4. GitHub issues contain outstanding and proposed work.
5. Git history, release CI and closed historical artifacts provide provenance, not current requirements.

Do not use deleted or historical implementation reports to determine current behavior. Before changing execution, persistence, provider integration or public contracts, use [retrieve-knowledge](.agents/skills/knowledge/retrieve-knowledge/SKILL.md) to read the relevant Cylon concept and check the corresponding public reference.

Keep changes on the narrowest coherent scope. Public documentation must not expose private implementation details. Engineering documentation must distinguish implemented behavior, qualification evidence and known limitations.

Run the smallest relevant build or test first. Run `./scripts/qualify.sh` for framework, persistence, packaging or cross-module changes. Do not add an implementation plan or historical qualification report to the repository; use the PR description for the change summary.

<!-- cylon:begin -->
## Cylon records

Use [using-cylon](.agents/skills/cylon/using-cylon/SKILL.md) to discover this repository's API.
Read plans and record agreement with [cylon-planning](.agents/skills/cylon/cylon-planning/SKILL.md).
Use [cylon-work-management](.agents/skills/cylon/cylon-work-management/SKILL.md) to read and update work items, executions, and reviews.
Use [retrieve-knowledge](.agents/skills/knowledge/retrieve-knowledge/SKILL.md) when work depends on stored project knowledge.
Use [write-knowledge](.agents/skills/knowledge/write-knowledge/SKILL.md) when a verified rule or source location changes.
Use [knowledge-review](.agents/skills/knowledge/knowledge-review/SKILL.md) for a requested review of stored concepts.

Select engineering and productivity skills by their declared purpose and invocation policy.
Use [what-next](.agents/skills/engineering/what-next/SKILL.md) to choose a workflow.
Use [to-plan](.agents/skills/engineering/to-plan/SKILL.md) and [to-work-items](.agents/skills/engineering/to-work-items/SKILL.md) to prepare work.
Use [implement](.agents/skills/engineering/implement/SKILL.md) for scoped work and [implement-plan](.agents/skills/engineering/implement-plan/SKILL.md) for a whole plan.
<!-- cylon:end -->
