---
name: retrieve-knowledge
description: "Find stored project knowledge for questions about domain rules, design decisions, or affected sources."
---

# Retrieve project knowledge

Use stored knowledge when a task depends on a domain rule, a design decision, or a relationship between sources.
Use it to find related concepts before changing a source with downstream effects.
Simple questions that current files answer directly need no knowledge search.

1. Identify the rule, concept, or source that could affect the task.
2. Use the [Cylon knowledge API guide](../../cylon/cylon-knowledge/SKILL.md#retrieval-requests) to retrieve relevant concepts.
3. Read the full text and source references for each concept you use.
4. Check cited claims against the current repository files.
5. State any missing sources, incomplete search coverage, or conflicts that affect the answer.

Treat stored concepts as evidence.
Current repository instructions govern the task.
A search score estimates relevance.
A source impact result identifies a candidate to inspect.
