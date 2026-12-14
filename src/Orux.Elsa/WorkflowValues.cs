using System.Text.Json;
using static Orux.Workflows.WorkflowValues;
using Elsa.Expressions.Models;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Memory;
using Orux.Core;

namespace Orux.Workflows;

// Native invocation memory is authoritative. Only outcome/source identities are
// persisted separately; neither aliases nor continuations duplicate value payloads.
/// <summary>Reads and updates the native value slots for a workflow invocation.</summary>
public static class WorkflowValues
{
    internal const string Format = "Orux:NativeValues";
    internal static string Slot(string key) => "orux.value." + key;
    private static ActivityExecutionContext Owner(ActivityExecutionContext context)
    {
        ActivityExecutionContext owner = context;
        while (owner.GetProperty<int>(Format) != 1 && owner.ParentActivityExecutionContext != null)
            owner = owner.ParentActivityExecutionContext;
        if (context.WorkflowExecutionContext.Properties.ContainsKey(
            "Orux:Values"
        ) || owner.GetProperty<int>(
            Format
        ) != 1)
            throw new InvalidDataException(
                "Incompatible development value state. "
                    + "Reset development state explicitly before resuming."
            );
        return owner;
    }

    internal static void Initialize(ActivityExecutionContext owner, WorkflowDesign graph) =>
        NativeSlots.Initialize(owner, graph);

    internal static void ValidateRestored(ActivityExecutionContext owner, WorkflowDesign graph) =>
        NativeSlots.ValidateRestored(owner, graph);
    internal static void ValidateContinuations(ActivityExecutionContext owner, WorkflowDesign graph)
    {
        ControlFlow flow = ControlFlow.For(graph);
        if (flow.Derived.Count == 0)
            return;
        var sources = new Dictionary<string, HashSet<string>>();
        foreach (WorkflowRow row in graph.Rows)
            CollectSources(owner, flow, row, sources);
        foreach (WorkflowRow row in graph.Rows)
        {
            string[] recorded = Names(owner, "continuation." + row.Id);
            HashSet<string> expected = sources.GetValueOrDefault(row.Id) ?? [];
            if (recorded.Length != expected.Count || !expected.SetEquals(recorded))
                throw new InvalidDataException(
                    $"Invalid operational continuation sources at {row.Id}."
                );
        }
    }

    private static void CollectSources(
        ActivityExecutionContext owner,
        ControlFlow flow,
        WorkflowRow row,
        Dictionary<string, HashSet<string>> sources
    )
    {
        string[] selected = Names(owner, "outcome." + row.Id);
        foreach (WorkflowRoute route in flow.Routes(row))
        {
            string key = TypedWorkflow.PortKey(row, route.Id);
            bool present = TryRead(owner, key, out OperationalValue<JsonElement> value);
            bool inferred = route.Id == "operational" && flow.Derived.ContainsKey(row.Id);
            if (inferred && IsWaiting(owner, flow, row, route, selected, present, value))
                continue;
            if (!present || value is Successful<JsonElement> || route.To == ControlFlow.Exit)
                continue;
            if (!selected.Contains(
                route.Id
            ))
                throw new InvalidDataException(
                "Unselected operational continuation."
            );
            if (!sources.TryGetValue(
                route.To!,
                out HashSet<string>? inputs
            ))
                sources[
                route.To!
            ] = inputs = [];
            inputs.Add(key);
        }
    }

    private static bool IsWaiting(
        ActivityExecutionContext owner,
        ControlFlow flow,
        WorkflowRow row,
        WorkflowRoute route,
        string[] selected,
        bool present,
        OperationalValue<JsonElement> value
    )
    {
        bool waiting = flow.RequiresSettlement.Contains(
            row.Id
        ) && owner.WorkflowExecutionContext.Bookmarks.Any(
            bookmark => bookmark.ActivityId == row.Id
                && bookmark.Name == WorkflowCancellation.SettlementBookmark
        );
        bool delivered = selected.Contains(route.Id);
        bool invalid = present != (waiting || delivered)
            || present && value is Successful<JsonElement>;
        if (invalid || (waiting && selected.Length != 0))
            throw new InvalidDataException($"Invalid inferred operational selection at {row.Id}.");
        if (delivered && (selected.Length != 1 || route.To == ControlFlow.Exit))
            throw new InvalidDataException($"Invalid inferred operational selection at {row.Id}.");
        return waiting;
    }
    private static bool TryRead(
        ActivityExecutionContext context,
        string key,
        out OperationalValue<JsonElement> value
    )
    {
        ActivityExecutionContext owner = Owner(context);
        if (key.StartsWith(
            "failure.",
            StringComparison.Ordinal
        ))
            key = "ports." + key[
            8..
        ] + ".failed";
        else if (!key.StartsWith(
            "ports.",
            StringComparison.Ordinal
        ) && !key.StartsWith(
            "vars.",
            StringComparison.Ordinal
        ) && !key.StartsWith(
            "working.",
            StringComparison.Ordinal
        ))
        {
            // Existing single-output source notation resolves to its selected real port.
            string? outcome = Names(owner, "outcome." + key).FirstOrDefault();
            if (outcome == null)
            {
                value = default;
                return false;
            }
            key = "ports." + key + "." + outcome;
        }
        if (owner.ExpressionExecutionContext.Memory.TryGetBlock(Slot(key), out MemoryBlock? block))
        {
            if (block.Value == null)
            {
                value = default;
                return false;
            }
            if (block.Value is not OperationalValue<JsonElement> operation)
                throw new InvalidDataException(
                "Invalid operational memory slot."
            );
            value = operation;
            return true;
        }
        value = default;
        return false;
    }

    private static string[] Names(
        ActivityExecutionContext owner,
        string key
    ) => owner.GetProperty<string[]>(
        "Orux:" + key
    ) ?? [];
    private static void Set(
        ActivityExecutionContext context,
        string key,
        OperationalValue<JsonElement> value
    )
    {
        if (value.Value == null)
            throw new JsonException("Uninitialised operational union.");
        ActivityExecutionContext owner = Owner(context);
        if (!owner.ExpressionExecutionContext.Memory.TryGetBlock(
            Slot(
            key
        ),
            out MemoryBlock? block
        ))
            throw new InvalidDataException(
            "Undeclared native value slot."
        );
        block.Value = value;
    }

    internal static void PendingSettlement(
        ActivityExecutionContext context,
        WorkflowRow row,
        OperationalValue<JsonElement> value
    ) =>
        Set(context, TypedWorkflow.PortKey(row, "operational"), value);

    /// <summary>Gets the current working Context for the activity.</summary>
    public static JsonElement WorkingContext(ActivityExecutionContext context, string activity) =>
        TryRead(
            context,
            "working." + activity,
            out OperationalValue<JsonElement> value
        ) && value is Successful<JsonElement> success
            ? success.Value : throw new InvalidDataException("Missing working Context.");

    /// <summary>Validates and stores the current working Context for the activity.</summary>
    public static void WorkingContext(
        ActivityExecutionContext context,
        string activity,
        JsonElement value
    )
    {
        ContextContract.Validate(value);
        Set(context, "working." + activity, new Successful<JsonElement>(value.Clone()));
    }

    internal static OperationalLookup ReadOperational(
        ActivityExecutionContext context,
        OperationalFailure? error = null
    ) => new View(
        context,
        error
    ).Read;

    // Each execution reads only the slots its selected bindings actually reference.
    private sealed class View(ActivityExecutionContext context, OperationalFailure? error)
    {
        private readonly Dictionary<string, OperationalValue<JsonElement>> admission = [];
        public OperationalValue<JsonElement>? Read(string key)
        {
            if (key == "error" && error != null)
                return new Successful<JsonElement>(
                    JsonSerializer.SerializeToElement(
                    error,
                    WorkflowDesign.Json
                )
                );
            if (key == "input" || key.StartsWith("vars.session.", StringComparison.Ordinal))
            {
                if (admission.TryGetValue(
                    key,
                    out OperationalValue<JsonElement> cached
                ))
                    return cached;
                IBlockState db = context.GetRequiredService<IBlockState>();
                if (db.BlockValue(context.ExecutionRunId(), key) is not { } serialized)
                    return null;
                OperationalValue<JsonElement> value = new Successful<JsonElement>(
                    JsonSerializer.Deserialize<JsonElement>(
                    serialized
                )
                );
                admission[key] = value;
                return value;
            }
            return TryRead(
                context,
                key,
                out OperationalValue<JsonElement> result
            ) ? result : (OperationalValue<JsonElement>?)null;
        }
    }

    internal static UnsuccessfulInput[] Continuations(
        ActivityExecutionContext context,
        WorkflowDesign graph,
        WorkflowRow row
    ) =>
        Names(Owner(context), "continuation." + row.Id).Order(StringComparer.Ordinal)
            .Select(
                source => new UnsuccessfulInput(
                "execution." + source,
                TryRead(
                    context,
                    source,
                    out OperationalValue<JsonElement> value
                ) ? value : throw new InvalidDataException(
                    "Missing operational continuation source."
                )
            )
            ).ToArray();

    internal static void Output(
        ActivityExecutionContext context,
        WorkflowDesign graph,
        WorkflowRow row,
        string[] outcomes,
        OperationalValue<JsonElement> value
    )
    {
        ActivityExecutionContext owner = Owner(context);
        WorkflowRoute[] declared = ControlFlow.For(
            graph
        ).Routes(
            graph.Rows.Single(
            r => r.Id == row.Id
        )
        ).ToArray();
        if (outcomes.Any(
            outcome => !declared.Any(
            route => route.Id == outcome
        )
        ))
            throw new InvalidDataException(
            "Undeclared output port."
        );
        foreach (WorkflowRoute? route in declared)
        {
            string key = TypedWorkflow.PortKey(row, route.Id);
            if (outcomes.Contains(route.Id))
                Set(context, key, value);
            else if (owner.ExpressionExecutionContext.Memory.TryGetBlock(
                Slot(
                key
            ),
                out MemoryBlock? block
            ))
                block.Value = null;
        }
        owner.SetProperty("Orux:outcome." + row.Id, outcomes);
        if (value is not Successful<JsonElement>)
            foreach (WorkflowRoute? route in declared.Where(
                r => outcomes.Contains(
                r.Id
            ) && r.To != "$finish"
            ))
                owner.SetProperty(
                    "Orux:continuation." + route.To,
                    Names(
                    owner,
                    "continuation." + route.To
                ).Append(
                    TypedWorkflow.PortKey(
                    row,
                    route.Id
                )
                ).Distinct().ToArray()
                );
    }

    internal static string Assign(
        ActivityExecutionContext context,
        WorkflowDesign graph,
        WorkflowVariable variable,
        JsonElement operand,
        bool add
    )
    {
        ValueSchema schema = ValueSchema.Compile(variable.Schema);
        if (add)
        {
            if (!TryRead(
                context,
                variable.Key,
                out OperationalValue<JsonElement> current
            ) || current is not Successful<JsonElement> success)
                throw new InvalidDataException("Uninitialised arithmetic operand.");
            schema.Validate(success.Value, variable.Key);
            operand = TypedWorkflow.Add(success.Value, operand, schema.Type);
        }
        schema.Validate(operand, variable.Key);
        context.GetRequiredService<Catalog>().Secrets.Reject(operand.GetRawText());
        Set(context, variable.Key, new Successful<JsonElement>(operand));
        return operand.GetRawText();
    }
}
file static class NativeSlots
{
    private static IEnumerable<string> Keys(
        WorkflowDesign graph
    ) => graph.Rows.SelectMany(
        row => ControlFlow.For(
        graph
    ).Routes(
        row
    ).Select(
        route => TypedWorkflow.PortKey(
        row,
        route.Id
    )
    )
    )
        .Concat(graph.Rows.Where(r => r.IsCustomAi).Select(r => "working." + r.Id))
        .Concat(graph.Data!.Variables.Where(v => v.Scope == "run").Select(v => v.Key));
    internal static void Initialize(ActivityExecutionContext owner, WorkflowDesign graph)
    {
        if (owner.WorkflowExecutionContext.Properties.ContainsKey("Orux:Values"))
            throw new InvalidDataException(
                "Incompatible development value state; explicit reset required."
            );
        if (owner.GetProperty<int>(Format) == 1)
            return;
        foreach (string key in Keys(graph))
        {
            var variable = new Variable<OperationalValue<JsonElement>?>
            {
                Id = Slot(
                key
            ),
                Name = Slot(
                key
            ),
                StorageDriverType = typeof(OperationalStorageDriver)
            };
            owner.DynamicVariables.Add(variable);
            MemoryBlock block = owner.ExpressionExecutionContext.Memory.Declare(variable);
            WorkflowVariable? declaration = graph.Data!.Variables.SingleOrDefault(
                v => v.Key == key
            );
            if (declaration != null
                && declaration.InitialValue.ValueKind != JsonValueKind.Undefined)
                block.Value = (OperationalValue<JsonElement>)new Successful<JsonElement>(
                    declaration.InitialValue
                );
        }
        owner.SetProperty(Format, 1);
    }

    internal static void ValidateRestored(ActivityExecutionContext owner, WorkflowDesign graph)
    {
        if (owner.GetProperty<int>(
            Format
        ) != 1)
            throw new InvalidDataException(
            "Unsupported native value format."
        );
        HashSet<string> expected = Keys(graph).Select(Slot).ToHashSet(StringComparer.Ordinal);
        Variable[] slots = owner.DynamicVariables.Where(
            v => v.Id.StartsWith(
            "orux.value.",
            StringComparison.Ordinal
        )
        ).ToArray();
        if (!expected.SetEquals(slots.Select(v => v.Id)) || slots.Length != expected.Count)
            throw new InvalidDataException("Invalid persisted native slot declarations.");
        if (owner.Properties.GetValueOrDefault(
                WorkflowInstanceStorageDriver.VariablesDictionaryStateKey
            ) is not VariablesDictionary entries ||
            entries.Keys.Any(
                key => key.StartsWith(
                "orux.value.",
                StringComparison.Ordinal
            ) && !expected.Contains(
                key
            )
            ) ||
            slots.Any(
                v => v.Name != v.Id
                    || v.GetType() != typeof(Variable<OperationalValue<JsonElement>?>)
                    || v.StorageDriverType != typeof(OperationalStorageDriver)
            ))
            throw new InvalidDataException("Invalid persisted native slot declarations.");
    }
}
