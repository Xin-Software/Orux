using System.Text.Json;
using static Orux.Core.TypedWorkflow;

namespace Orux.Core;

internal sealed class WorkflowBindingValidation(
    TypedWorkflow workflow,
    WorkflowDesign graph,
    Catalog catalog,
    WorkflowRow row,
    HashSet<string> available,
    HashSet<string>? unconditional
)
{
    internal void Check()
    {
        CheckRecovery();
        CheckRevisions();
        ValueSchema? output = workflow.IndependentOutputs(row) ? null : workflow.Output(row);
        CheckAssignments();
        CheckRoutes();
        CheckTools();
        CheckSettings();
        CheckProvider();
        CheckPrompt();
        CheckConstruction(output);
        CheckVariable(output);
        if (row.Kind == "Condition")
            CheckCondition();
        else
            CheckInput();
    }

    private ValueSchema Binding(string key)
    {
        (string? id, ValueSchema? schema, string[]? path) = workflow.Source(key);
        if (id != "input" && !available.Contains(id) && !(available.Contains(
            "$operational"
        ) && row.RecoveryInput == null))
            throw new InvalidDataException($"{key} is not available on every incoming route.");
        foreach (string part in path)
            schema = schema.Property(part)
                ?? throw new InvalidDataException($"Property {key} is missing or optional.");
        return schema;
    }

    private ValueSchema RecoveryBinding(string key)
    {
        string id = workflow.Source(key).Key;
        if (row.RecoveryInput != null && id != "input"
            && !(unconditional ?? available).Contains(id))
            throw new InvalidDataException($"{key} is not available on every recovery path.");
        return Binding(key);
    }

    private void CheckRecovery()
    {
        if (workflow.OperationalReturn(row)
            && (!available.Contains("$operational") || row.Value != null))
            throw new InvalidDataException(
                "Return without an application outcome requires a guaranteed " +
                "operational continuation and no value binding."
            );
        if (graph.UsesExplicitScheduling && row.Routes.Any(r => r.Id == "failed"))
            throw new InvalidDataException(
                "Use an operational continuation and explicit recovery input " +
                "instead of historical failed routes."
            );
        if (row.RecoveryInput is { } recovery)
            CheckRecoveryInput(recovery);
    }

    private void CheckRecoveryInput(ValueBinding recovery)
    {
        bool boundary = row.Kind is "Workflow Input" or "Return" or "Parallel";
        bool synchronization = row.Kind is "Join" or "Merge" or "Race";
        bool control = row.Kind is "Loop" or "Cancel" or "Wait for settlement";
        if (boundary || synchronization || control || row.Right != null)
            throw new InvalidDataException(
                "Recovery input requires an ordinary single-input operation."
            );
        recovery.Check(
            workflow.Input(row) ?? Primitive("string"),
            key => key == "error" || key.StartsWith("error.", StringComparison.Ordinal)
                ? workflow.SourceSchema(key)
                : RecoveryBinding(key),
            row.Id + ".recoveryInput"
        );
    }

    private void CheckRevisions()
    {
        foreach (string key in row.Tools ?? [])
            if (row.ToolRevisions?.GetValueOrDefault(key) != catalog.ToolRevision(key))
                throw new InvalidDataException("Tool revision changed.");
        if (row.ToolContract is { } pinned && !MatchesContract(pinned))
            throw new InvalidDataException(
                "Selected tool revision differs from the pinned contract."
            );
    }

    private bool MatchesContract(PinnedToolContract pinned)
    {
        if (catalog.PinTool(row) is not { } active)
            return false;
        if (pinned.Background != active.Background)
            return false;
        return pinned.Binding == active.Binding
            && pinned.Revision == active.Revision
            && JsonElement.DeepEquals(pinned.Input, active.Input)
            && JsonElement.DeepEquals(pinned.Output, active.Output);
    }

    private void CheckAssignments()
    {
        if (row.ToolAssignmentIds != null && (row.Kind != "Intelligent Dispatch"
            || row.ToolAssignmentIds.Values.Distinct().Count() != row.ToolAssignmentIds.Count ||
            row.ToolAssignmentIds.Any(
                p => !(row.Tools ?? []).Contains(p.Key)
                    || !WorkflowDesign.Identifier(p.Value)
                    || !catalog.TryCallable(p.Key, out _)
            )))
            throw new InvalidDataException(
                "Callable assignment IDs must uniquely identify configured workflows."
            );
    }

    private void CheckRoutes()
    {
        foreach (WorkflowRoute route in row.Routes)
        {
            if (row.Kind == "Choice" && route.Id is not ("failed" or "operational"))
            {
                WorkflowPortValue port = route.Output ?? throw new InvalidDataException(
                    "Declare a type and literal value for each Choice option."
                );
                workflow.Output(row, route.Id).Validate(port.Value, row.Id + "." + route.Id);
            }
            else if (route.Output != null)
                throw new InvalidDataException(
                    "Literal output is only supported on Choice option ports."
                );
        }
    }

    private void CheckTools()
    {
        if (new[] { row.Provider, row.Model, row.ReasoningEffort }.Any(
            s => s != null && WorkflowDesign.Binding.IsMatch(s)
        ))
            throw new InvalidDataException(
                "Use an inferenceSettings binding for a dynamic provider, " +
                "model or reasoning effort."
            );
        if (row.ToolArguments != null && row.ToolArguments.Any(
            pair => pair.Value == null || !(row.Tools ?? []).Contains(pair.Key)
        ))
            throw new InvalidDataException(
                "Bound arguments must identify a configured tool revision."
            );
        foreach (string tool in row.Tools ?? [])
            CheckTool(tool);
    }

    private void CheckTool(string tool)
    {
        catalog.TryCallable(tool, out CallableWorkflow? callable);
        if (row.Kind == "Intelligent Dispatch" && callable?.Outcomes != null
            && row.ToolAssignmentIds == null)
            throw new InvalidDataException(
                "Assign callable outcome ports for this Inference activity."
            );
        if (row.ArgumentsFor(tool) is not { } bound)
            return;
        bool permitsArguments = row.Kind is "Managed Agent" or "Custom Agent"
            or "Intelligent Dispatch";
        if (!permitsArguments || callable == null || !callable.Input.ObjectParameters())
            throw new InvalidDataException(
                "Workflow-bound arguments require a callable object contract."
            );
        var parameters = ValueSchema.Compile(callable.Input.ToolParameters());
        if (parameters.Document.TryGetProperty(
            "enum",
            out _
        ))
            throw new InvalidDataException("Cannot project enumerated objects.");
        foreach ((string? key, ValueBinding? binding) in bound)
        {
            ValueSchema property = parameters.Property(
                key,
                false
            ) ?? throw new InvalidDataException("Unknown bound callable property.");
            (binding ?? throw new InvalidDataException("Missing callable binding.")).Check(
                property,
                RecoveryBinding,
                tool + "." + key
            );
        }
    }

    private void CheckSettings()
    {
        foreach ((string? name, ValueBinding? binding) in row.InferenceSettings ?? [])
        {
            if (!row.IsAi || !Settings.TryGetValue(name, out ValueSchema? schema)
                    || binding == null || MissingProvider(name))
                throw new InvalidDataException(
                    "Select a named provider for inference setting bindings."
                );
            binding.Check(schema, RecoveryBinding, name);
            if (binding.Kind == "literal" && name is ("tools" or "skills"))
                CheckSelection(name, binding);
        }
    }

    private bool MissingProvider(string name)
    {
        if (name is "skills" or "tools" or "model")
            return false;
        return row.Provider == null && !row.InferenceSettings!.ContainsKey("provider");
    }

    private void CheckSelection(string name, ValueBinding binding)
    {
        string[]? allowed = name == "tools" ? row.Tools : row.Skills;
        if (binding.Value.EnumerateArray().Any(v => !(allowed ?? []).Contains(v.GetString())))
            throw new InvalidDataException(
                "Resource selection exceeds the activity's configured resources."
            );
    }

    private string? Known(string key, string? configured)
    {
        if (!row.InferenceSettings!.TryGetValue(key, out ValueBinding? bound))
            return configured;
        return bound.Kind == "literal" ? bound.Value.GetString() : null;
    }

    private void CheckProvider()
    {
        if (!row.IsAi || row.InferenceSettings is not { Count: > 0 } settings)
            return;
        string? provider = Known("provider", row.Provider);
        string? model = Known("model", row.Model);
        if (provider != null)
        {
            Resource? resource = catalog.Resources.FirstOrDefault(
                r => r.Type == "provider" && r.Id == provider
            );
            if (resource?.Capabilities is not IWorkflowResourceValidation capabilities)
                throw new InvalidDataException("Unknown provider connection.");
            if (capabilities.Validate(
                row with
                {
                    Model = model ?? "{{model}}",
                    ReasoningEffort = Known("reasoningEffort", row.ReasoningEffort)
                }
            ) is { } issue)
                throw new InvalidDataException(issue);
        }
        else if (!settings.ContainsKey("provider") && model != null && model != "session.model"
            && !catalog.Models.Any(m => m.Id == model && WorkflowDesign.ModelAllowed(m, graph.Id)))
            throw new InvalidDataException("Model profile unavailable.");
    }

    private void CheckPrompt()
    {
        if (WorkflowDesign.Human(row.Kind) && row.Value != null && row.Text != "")
            throw new InvalidDataException("Choose one prompt source.");
        bool invalidResponse = row.ResponseSchema != null && !StructuredResult(row)
            && row.Kind is not ("Managed Agent" or "Managed Inference" or "Text input");
        bool invalidText = row.Text.Length > 0 && !WorkflowDesign.Human(row.Kind);
        if (invalidResponse || row.Schema != null || invalidText || row.Operand != null)
            throw new InvalidDataException("Choose typed inputs and routes for this workflow.");
    }

    private void CheckConstruction(ValueSchema? output)
    {
        if (!StructuredResult(row) && row.Kind != "Format text")
            return;
        string expected = row.Kind switch
        {
            "Construct Object" => "object",
            "Construct Array" => "array",
            "Convert" => "convert",
            "Fallback" => "coalesce",
            _ => "template"
        };
        if (row.Value?.Kind != expected)
            throw new InvalidDataException($"{row.Kind} requires a {expected} binding.");
        if (row.Kind == "Construct Object" && output!.Type is not ("object" or "context")
            || row.Kind == "Construct Array" && output!.Type != "array")
            throw new InvalidDataException(
                "Construction requires the corresponding structured contract."
            );
    }

    private void CheckVariable(ValueSchema? output)
    {
        if (row.Kind != "Set variable" || row.Op != "add")
            return;
        if (output!.Type is not ("integer" or "number") || output.Nullable || !CanReadVariable())
            throw new InvalidDataException(
                "Add requires an initialised non-null numeric variable."
            );
    }

    private bool CanReadVariable()
    {
        string key = workflow.Variable(row).Key;
        return available.Contains(key)
            && (row.RecoveryInput == null || (unconditional ?? available).Contains(key));
    }

    private void CheckCondition()
    {
        if (row.Value?.Kind != "reference" || row.Value.Source == null)
            throw new InvalidDataException("Select a typed comparison source.");
        ValueSchema left = Binding(row.Value.Source);
        bool nullTest = row.Op is "isNull" or "isNotNull";
        if (!Operators(left).Contains(row.Op) || nullTest && row.Right != null)
            throw new InvalidDataException("Unsupported comparison for the selected type.");
        row.Value.Check(left, Binding, "left");
        if (!nullTest)
            (row.Right ?? throw new InvalidDataException("Missing right operand.")).Check(
                Comparison(left),
                Binding,
                "right"
            );
    }

    private void CheckInput()
    {
        if (row.Right != null)
            throw new InvalidDataException("Unexpected comparison operand.");
        ValueSchema? input = workflow.Input(row);
        switch ((row.Value, input))
        {
            case (null, _) when WorkflowDesign.Human(row.Kind):
                new ValueBinding("template", JsonSerializer.SerializeToElement(row.Text))
                    .Check(Primitive("string"), Binding, "prompt");
                break;
            case (var value, { } expected):
                (value ?? throw new InvalidDataException("Missing activity input."))
                    .Check(expected, Binding, "input");
                break;
            case (not null, _):
                throw new InvalidDataException("Unexpected activity input.");
        }
    }
}
