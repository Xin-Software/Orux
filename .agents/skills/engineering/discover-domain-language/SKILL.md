---
name: discover-domain-language
description: Discover established domain language in a repository and agree glossary entries with the user.
disable-model-invocation: true
---

# Discover Domain Language

Start this workflow only when the user explicitly invokes it.

## Find a starting area

Read the existing glossary and follow the glossary map if one exists. Use any area the user names.

Dispatch a read-only discovery subagent. If the area is open, ask it to identify promising areas from the repository. Look for application workflows, public library APIs, or distinct domains in a monorepo. Use tests, documentation, and user-facing text to check how the code uses each term.

Choose a starting area when the evidence points clearly to one. If several areas look equally useful, ask the user to choose from two or three named areas.

## Run discovery alongside the discussion

Ask the subagent to return a small group of related candidates from the selected area. For each candidate, request observed names, behavior, source locations, and conflicting evidence. Ask for a concrete scenario that distinguishes plausible meanings. If delegation is unavailable, do the discovery yourself and tell the user.

When the first batch arrives, give the subagent a follow-up assignment before asking the user the first question. Ask it to check adjacent concepts and conflicting usage within the selected area. Have it return the next small batch with evidence. Continue the discussion while it works.

Check the cited evidence and compare each candidate with the glossary before presenting it. Treat implementation names as evidence of usage. Ask the user to settle each ambiguity with a concrete scenario and a recommended term or definition. Use the questioning technique in [grilling](../../productivity/grilling/SKILL.md) to resolve one ambiguity at a time.

Use [domain-modeling](../domain-modeling/SKILL.md) to record each agreed term and meaning as soon as the user confirms them. Put each entry in its applicable glossary. Keep unresolved candidates in the discussion.

Keep incoming candidates for the next round while the user works through the current round. Use the user's answers to decide which candidates still matter. Start the next round with relevant candidates or open questions. If discovery is still running, tell the user what is pending and continue when the evidence arrives. If delegation is unavailable, do a focused follow-up pass yourself between rounds.

## Close the session

After each round, summarize recorded entries, open questions within scope, and the status of any follow-up discovery. Follow related concepts within the agreed area. Ask the user before expanding that area.

Finish when the user confirms that the agreed area has enough glossary coverage and accepts any deferred questions. If the user pauses, keep the agreed entries and summarize where to resume.

End outstanding discovery when the user confirms completion or asks to pause.
