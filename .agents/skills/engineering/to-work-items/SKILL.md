---
name: to-work-items
description: Break an agreed Cylon plan into verifiable work items with explicit dependencies.
disable-model-invocation: true
---

# Turn a plan into work items

1. Verify that the agreed revision matches the current plan revision.
   Read its acceptance checklist and the relevant code.
   Follow `GLOSSARY-MAP.md` when it exists.
   Use terms from the relevant `GLOSSARY.md` if it exists.
   Otherwise, use the repository vocabulary.
   Apply these terms to work-item titles and descriptions.
   Check ADRs for the affected context.
2. Draft vertical slices that each deliver a narrow result through the affected layers. Size each item for one fresh session.
3. Map each plan checklist item to the work that produces its evidence.
4. Give each work item an outcome, verification criteria, and a verification method.
5. Add a dependency only when one item needs another item's result.
6. Resolve uncertainties that affect the agreed scope before recording work.
7. Present titles, outcomes, and blocker relationships for agreement. Refine the breakdown with the user before recording it.
8. Create the items through [Cylon work management](../../cylon/cylon-work-management/SKILL.md). Use their stored IDs to set criteria and dependencies.
9. Mark the prepared items ready. Items with unfinished dependencies enter the execution order after those dependencies complete.
10. Re-read each item and verify its plan ID, criteria, dependencies, and ready status.
11. Report the source revision, work item IDs, dependencies, and stored statuses.

For a large mechanical refactor, expand first, migrate in batches, then remove the old path.
Make migration batches depend on the expansion.
Make cleanup depend on all migration batches.
If batches need combined verification, state where that verification occurs.
