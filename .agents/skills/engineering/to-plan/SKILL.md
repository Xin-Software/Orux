---
name: to-plan
description: Turn a design discussion into a Cylon plan with a verifiable acceptance checklist.
disable-model-invocation: true
---

# Turn a discussion into a plan

Synthesize the current discussion. Use a design skill when the user wants to explore open decisions.

1. Read the discussion, relevant knowledge, and current sources.
2. Identify the user problem, affected users, and intended outcome.
3. Capture agreed decisions, scope, exclusions, and unresolved questions.
4. Convert expected behavior into an observable acceptance checklist.
5. Choose the highest existing test seams that verify the expected behavior. Record relevant test precedents and verification limits.
6. Ask the user to resolve open decisions that affect scope or acceptance.
7. Use [Cylon planning](../../cylon/cylon-planning/SKILL.md) to record the plan and its checklist.
8. Report the plan ID, revision, and agreement status.

Use the current Cylon plan as the authoritative record.
Record agreement only after the user approves the specific revision and checklist.
Verify the stored agreed revision before reporting approval.
If the user wants the optional breakdown method, point them to [to-work-items](../to-work-items/SKILL.md) for explicit invocation.

## Plan body

Record the problem, proposed solution, user outcomes, implementation decisions, testing decisions, and exclusions.
Follow `GLOSSARY-MAP.md` when it exists.
If the context has a `GLOSSARY.md`, use its terms throughout the plan.
Otherwise, use the repository vocabulary.
Check ADRs for the affected context.
Place observable completion conditions in the Cylon checklist.
