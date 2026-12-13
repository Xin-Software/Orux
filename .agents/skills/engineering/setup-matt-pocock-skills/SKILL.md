---
name: setup-matt-pocock-skills
description: "Set up the Cylon repository and optional engineering and productivity skills."
disable-model-invocation: true
---

Run `cylon init --with-extra-skills` from the target Git repository when the user requests setup.
Check `cylon status` and follow [API discovery](../../cylon/using-cylon/SKILL.md) when the repository needs its API.

Follow the repository instructions for domain documentation.
For a single context, read the root `GLOSSARY.md` if it exists.
If `GLOSSARY-MAP.md` exists, follow it to the glossary for the relevant context.
Check the ADRs for that context.
Use [domain modeling](../domain-modeling/SKILL.md) when the project needs to resolve a term or record a design decision.
