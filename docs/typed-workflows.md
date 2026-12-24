[Documentation](README.md)

# Workflow data reference

For graphical editing and draft testing, see [Build and edit workflows](workflows.md). This reference describes the values an authored workflow can accept, pass between activities and return to callers.

## Contracts and compatibility

A workflow has one **Workflow Input** and at least one named outcome. A **Return** selects an outcome and supplies its value. Several exclusive routes can return the same outcome. For integrations, use `data.version = 2`, `scheduling = "explicit"`, `callable.input` and `callable.outcomes`. Each of the 1–16 outcomes has an `id`, `label` and `schema`. A Return uses `outcome` and a `value` binding. See [OpenAPI](openapi.json) and the [RPC reference](api.md).

| Type or feature | Supported contract |
| --- | --- |
| Primitives | `string`, `boolean`, `integer`, `number`, `null` |
| Nullable | Two-element type array containing one base type and `null` |
| Number | Inclusive bounds, absolute value up to 9,007,199,254,740,991 and an exact supported round trip |
| String | `maxLength` up to 4,194,304 Unicode scalar values |
| Array | One `items` schema, `maxItems` defaults to 256 and accepts up to 1,024 |
| Object | Up to 64 named properties, `required` and Boolean `additionalProperties`, which defaults to `true` |
| Enumeration | 1–64 distinct values within the enclosing type |
| Metadata and references | `description`, or a schema consisting only of a qualified `$ref` |
| Model Context | `{"type":"context"}` for bounded structured model messages |

Unknown schema keywords are errors. Patterns, formats, arbitrary unions, recursive types, external schemas and array indexing are outside the supported subset. Treat dates as strings. Schema compilation is bounded to a depth of 12, 256 visits and 128 KiB of schema text. [Capacity settings](capacity.md) limit encoded values, Context, typed envelopes, tools and transport separately.

Assignment is directional. The source schema must guarantee the destination's required fields, type, bounds and nullability. An integer can widen to a number. An open object cannot satisfy a closed destination. An explicit conversion can check a value at runtime when the editor cannot establish compatibility in advance.

## Published revisions

Orux stores the resolved design and an execution fingerprint in each published JSON file.
Edit a draft and publish it to change a workflow.
Orux compiles the pinned design for Elsa and checks the fingerprint before import.
Use `workflow/manage/revision` to inspect the design and generated Elsa definition.

## Activity settings

For **Load Text** and **Load Skill**, omit `fileSource` to use the input directly.
Set `fileSource` to `{}` to read files from the session directory.
For **Load Text**, set `fileSource.separator` to join matching files with custom text.
For **Loop**, set `loop.repeatOutcome` to the outcome that supplies the next input.

## Variables, expressions and operations

Select **Advanced** in **Editor mode** to edit bindings directly. Binding lists show activity titles. For example, `Reviewer · done · string` identifies the string output from the Reviewer activity's `done` port.
If activities share a title, the editor adds their IDs in parentheses. Saved bindings use IDs, so you can rename activities without breaking references.

![Typed data shows the Text input output selected under Return value binding.](images/binding.png)

| Binding | Meaning |
| --- | --- |
| `literal` | A value entered directly, preserving its type. |
| `reference` | A specific output or variable, such as `ports.ACTIVITY.PORT`, `vars.NAME` or `vars.session.NAME`. |
| `template` | Text with inserted values. Objects are formatted as JSON. |
| `object`, `array` | Values built from individually bound fields or ordered items. |
| `convert` | An explicit conversion, such as parsing JSON text or choosing how to round an integer. |
| `has` | Test whether the named property exists. A present null counts as present. |
| `safe` | Read a property, using null when the parent or property is absent or null. |
| `require` | Read a property and fail when the parent or property is absent or null. |
| `coalesce` | Use a fallback binding when the parent or named property is absent or null. |
| `optional` | Omit an optional field or array item when its source property is absent. A present null remains a value. |

A variable has a name, scope, schema and optional initial value. An uninitialised variable has no value. Explicit null is an initial value only for a nullable schema. **Run** scope starts fresh for each execution. **Session** scope shares values by name and matching schema. Each nested call receives an isolated view. Orux applies initial values to missing entries. See [session reconciliation](environments.md#sharing-state).

## Routes, outcomes and recovery

- **Choice** and **Confirmation** select an outcome from the answer. **Condition** uses an equality or numeric comparison. An application outcome such as rejected can still be a completed execution.
- **Parallel** starts each branch. **Join** waits for all expected parallel contributions. **Merge** brings alternative paths together. Converge an alternative within a branch before it enters Join. Publication rejects conflicting concurrent variable access, premature Return, unavailable values and unsupported cycles.
- **Loop** repeats a pinned callable workflow. Choose the repeat outcome and supply an initial value. The repeat outcome's result becomes the next input. The other child outcomes become exit ports. Keep one exit outcome in addition to the repeat outcome.
- **Call workflow** exposes a port for each child outcome. **Intelligent Dispatch** exposes ports for the outcomes of each assigned callable. Obtain declared port IDs from `workflow/manage/contracts` when integrating through the API.
- **Race** selects a winner. Use **Wait for settlement** where required before returning from the workflow. Cancellation requests are best-effort. Check actual settlement before relying on a cancelled operation's side effects.

<a id="intrinsic-operational-propagation-net-11"></a>

### Handle failure and cancellation

The editor shows where **Failure** and **Cancelled** continue. They can bypass a step that requires successful input. Use **Add operational continuation** to choose a handler explicitly. In **Advanced** mode, use **Recover from upstream failure** to supply a compatible replacement input. Choose values available on that path. A recovery binding can use `error.code`, `error.message` and available error evidence. Cancellation still propagates. Open **Execution details** to see which routes ran. A run can complete with an operational failure or cancellation independently of the named application outcomes.

![The Advanced inspector shows recovery settings and the Failure or cancellation route.](images/failure.png)

## Catalogue and revision lifetime

A workflow can define a type locally and reference it with `{"$ref":"local:Finding"}`. Server-wide types use `global:ReviewResult` or an exact revision such as `global:ReviewResult@2`. Orux resolves them from the selected catalogue. Published workflows and registered tools retain the resolved types they were checked against.

Use **Resources → Types** to register, inspect, export or retire shared types. Check dependencies before retiring or removing a type. Retirement removes the latest alias while preserving exact revisions. CLI catalogue changes are loaded at server startup. See `orux types --help` and the [API reference](api.md#workflow-management).

![The shared type editor shows ReviewResult revision 1, Inspect dependencies and Retire type.](images/types.png)

## Model activities

| Activity | Use it to |
| --- | --- |
| **Managed Inference** | Make one model request from text. |
| **Managed Agent** | Have a conversation from text and let the model call assigned tools. |
| **Custom Inference** | Make one model request with explicit Context. |
| **Custom Agent** | Manage the model's Context while allowing it to call assigned tools. |
| **Intelligent Dispatch** | Use one model request to select one assigned callable workflow and continue from its outcome. |

The provider and model belong to the activity. Dynamic settings can narrow assigned tools and skills. Workflow-owned tool arguments stay under workflow control, and the model cannot supply those fields. Assign tools explicitly and check the caller's permissions. A provider can restrict model settings or structured output. Orux checks a declared result schema before passing the result downstream.

Use **Create Context**, **Append Context** or **Select Context** to build or transform explicit model messages. A callable Context manager for a custom activity must return Context on the selected outcome before the model request proceeds. Custom activities take their instructions and prior messages from the supplied Context. Managed Agent history belongs to one workflow revision and activity in a session. Successful checkouts publish changes. Orux rejects model binding changes before dispatch. Managed Inference uses a single request. Leave the request ceiling blank to inherit deployment and model limits. See [managed conversation](capacity.md#managed-conversation).

### Load text and skills

Use **Load Text** for instructions, prompt templates or documents.
Use **Load Skill** for named guidance with a description and instructions.

| Source | Load Text | Load Skill |
|---|---|---|
| Direct | Enter text or insert a binding. | Enter the name, description and instructions. |
| From file | Enter a path such as `./AGENTS.md` or a pattern such as `notes/*.md`. | Enter a path or a pattern such as `./.agents/skills/**/SKILL.md`. |

![Load Skill uses From file and a recursive pattern.](images/load-skill.png)

Direct inputs work without an environment. For files, run the workflow in a [session with an environment](environments.md).
Paths start in the session working directory. Use `*` within one directory or `**` across subdirectories.
Orux rejects absolute paths and parent traversal. It skips symbolic links.
An explicit pattern must match at least one file.

Orux reads UTF-8 files in path order. **Load Text** joins them with two newlines by default.
Change **Separator** to use different text. **Load Skill** returns an array, even for one skill.
Use unique names. Each skill file starts with a header like this.

```markdown
---
name: review
description: Review a proposed change.
---
Check the change for errors and missing tests.
```

Use single lines for the name and description. Project skills accept quoted values and ignore extra header fields.
Server registration requires the two fields in the order shown. The directory name must match the registered skill name.
Each selection can contain up to 64 files. Each file must fit in one 32,000-byte page including JSON encoding.
Large selections use multiple sandbox calls. The usual tool, value and context limits apply.

#### Supply a custom activity

1. Connect the loaders before **Create Context**.
2. Set **Message** to the user input.
3. Optionally bind **Instructions** to the **Load Text** output.
4. Optionally bind **Skills** to the **Load Skill** output.
5. Connect **Create Context** to **Custom Agent** or **Custom Inference**.

![Create Context has separate message, instructions and skills inputs.](images/context.png)

**Append Context** and **Select Context** preserve the skills. A replacement Context must supply any skills you want to keep.

#### Choose when the model receives instructions

Both agent activities default to **On demand**. The model sees names and descriptions.
It can request full instructions by calling `read_skill`. Use a model with tool support.
Select **Always include** for guidance that applies to every request.
Both inference activities always include the full skill instructions. They have no loading selector.

![Custom Agent offers a Skill loading selector.](images/skill-loading.png)

Managed activities can use server skills under **Inference settings → Skills**.
Managed Agent can also [inherit project guidance](environments.md#add-an-environment-in-the-web-client).
A selected server skill takes precedence over an inherited skill with the same name.

[Editable workflow examples](../examples/typed-workflows/README.md) · [Compatibility and development state](development.md#development-state)

<a id="upgrading-workflows"></a>

## Upgrade stored workflows

Suspended work keeps its pinned revision. If a workflow relies on a skipped numeric initialisation during failure recovery, finish its active executions and initialise the variable on every relevant path before publishing a corrected revision. Use the [administrator setup guidance](administration.md#start-with-current-development-state) for installed state and [development state guidance](development.md#development-state) for incompatible pre-release formats.
