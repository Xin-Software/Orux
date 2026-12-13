---
name: implement
description: "Implement scoped work from the current discussion, a Cylon plan, or work items."
disable-model-invocation: true
---

Implement the work the user identified.

1. Use the agreed discussion for small work. Read any referenced plan or items through [Cylon API discovery](../../cylon/using-cylon/SKILL.md).
2. State the title and confirm the scope. Ask if the reference is ambiguous.
3. For linked work, check the plan revision and the item criteria. Use [execution records](../../cylon/cylon-work-management/SKILL.md#start-complete-and-review-an-execution) to track the attempt.
4. Use [TDD](../tdd/SKILL.md) where practical at agreed seams.
5. Run relevant build or type checks and focused tests during implementation. Run the full suite at the end and report gaps.
6. Use [code review](../code-review/SKILL.md) on the diff and acceptance criteria. Fix findings and verify the fixes.
7. Commit the work to the current branch. Record the commit, check results, and review against any linked work item.
