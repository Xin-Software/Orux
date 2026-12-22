using System.Text.Json;
using System.Text.RegularExpressions;
using static Orux.Core.WorkflowDesign;

namespace Orux.Core;

internal sealed class WorkflowValidation(WorkflowDesign design, Catalog catalog)
{
    private readonly List<string> errors = [];
    private WorkflowRow[] Rows => design.Rows;
    private string Start => design.Start;

    internal string[] Check()
    {
        if (!ValidStructure())
            return ["Give the workflow an ID, title and 1–64 blocks."];
        if (design.Data?.Version != 2
            || !design.UsesExplicitScheduling
            || design.Callable?.Input.Type != "schema"
            || design.Callable.Outcomes == null)
        {
            return [
                "Workflows require typed data version 2, explicit scheduling, a schema input and "
                    + "named terminal outcomes. Recreate obsolete development definitions."
            ];
        }
        WorkflowDesign pinned;
        try
        {
            pinned = design.PinTypes(catalog);
            CheckCallable(pinned);
        }
        catch (InvalidDataException e)
        {
            return [e.Message];
        }
        CheckBoundaries();
        HashSet<string> ids = Rows.Select(r => r.Id).ToHashSet();
        if (ids.Count != Rows.Length || !ids.Contains(Start))
            errors.Add("Choose one entry and use unique block IDs.");
        foreach (WorkflowRow row in Rows)
            new WorkflowRowValidation(row, pinned, catalog, ids, errors).Check();
        if (errors.Count == 0)
            CheckReachability();
        if (errors.Count == 0)
            errors.AddRange(WorkflowConnections.Validate(pinned, catalog));
        return errors.ToArray();
    }

    private bool ValidStructure() =>
        Identifier(design.Id)
        && design.Title is { Length: > 0 and <= 256 }
        && Rows is { Length: > 0 and <= 64 }
        && !Rows.Any(r => r == null || r.Routes == null || r.Routes.Any(e => e == null));

    private void CheckCallable(WorkflowDesign pinned)
    {
        if (pinned.Data != null && pinned.Callable?.Input.Type == "schema"
            && pinned.Rows.Any(r => r.Id == Start && Human(r.Kind)))
            errors.Add(
                "A typed callable must start with a data activity. "
                    + "Place human questions after its entry."
            );
        if (pinned.Callable is { } contract)
            catalog.ValidateCallable(
                new(
                    design.Id,
                    design.Id,
                    "draft",
                    contract.Description,
                    contract.Input,
                    contract.Grants,
                    contract.Outcomes
                )
            );
    }

    private void CheckBoundaries()
    {
        if (!design.HasExplicitBoundary)
        {
            errors.Add("Named terminal outcomes require Workflow Input and Return activities.");
            errors.Add("Explicit scheduling requires typed Workflow Input and Return boundaries.");
            return;
        }
        if (Rows.Count(r => r.Kind == "Workflow Input") != 1
            || Rows.FirstOrDefault(r => r.Id == Start)?.Kind != "Workflow Input")
            errors.Add("An explicit workflow must have exactly one Workflow Input at its entry.");
        if (!Rows.Any(r => r.Kind == "Return"))
            errors.Add("Implement the declared output contract with a Return activity.");
        foreach (WorkflowRow r in Rows)
            CheckBoundaryRoutes(r);
    }

    private void CheckBoundaryRoutes(WorkflowRow r)
    {
        if (r.Routes.Any(e => e.To == Start))
            errors.Add(
                $"{r.Id} · Workflow Input cannot be reactivated. "
                    + "Loop over an internal region instead."
            );
        if (r.Kind == "Return"
            && (r.Routes.Length != 1 || r.Routes[0].Id != "done" || r.Routes[0].To != "$finish"))
            errors.Add(
                $"{r.Id} · Return completes the declared outcome directly "
                    + "and cannot continue execution."
            );
        if (r.Kind != "Return" && r.Routes.Any(e => e.To == "$finish"))
            errors.Add($"{r.Id} · Connect terminal execution paths to a Return activity.");
    }

    private void CheckReachability()
    {
        HashSet<string> reachable = [];
        Stack<string> todo = new();
        todo.Push(Start);
        while (todo.TryPop(out string? id))
        {
            if (!reachable.Add(id))
                continue;
            foreach (WorkflowRoute edge in Rows.Single(r => r.Id == id).Routes)
                if (edge.To != "$finish")
                    todo.Push(edge.To!);
        }
        foreach (WorkflowRow? row in Rows.Where(r => !reachable.Contains(r.Id)))
            errors.Add($"{row.Id} · Unreachable block.");
    }
}

internal sealed class WorkflowRowValidation(
    WorkflowRow row,
    WorkflowDesign pinned,
    Catalog catalog,
    HashSet<string> ids,
    List<string> errors
)
{
    private void Error(string message) => errors.Add($"{row.Id} · {message}");

    internal void Check()
    {
        if (!ValidId() || !catalog.Activities.ContainsKey(row.Kind)
            || string.IsNullOrWhiteSpace(row.Title) || row.Text == null)
        {
            Error("Invalid block ID, type, title or configuration.");
            return;
        }
        if (catalog.Activities[row.Kind].Fields.Contains("model"))
            CheckModel();
        CheckInvocation();
        CheckHistory();
        CheckGuidance();
        CheckFileSource();
        CheckContext();
        CheckTools();
        CheckVariables();
        CheckCancellation();
        CheckLoop();
        CheckComparison();
        CheckOutputs();
        BlockDescriptor? extension = catalog.Activities.GetValueOrDefault(row.Kind);
        CheckConfiguration(extension);
        string[] ports;
        try
        {
            ports = ExpectedPorts(extension);
        }
        catch (InvalidDataException e)
        {
            Error(e.Message);
            return;
        }
        CheckPorts(ports);
        CheckTemplates();
    }

    private void CheckGuidance()
    {
        bool validLoading = row.Kind switch
        {
            "Managed Agent" or "Custom Agent" =>
                row.SkillLoading is null or "alwaysInclude" or "onDemand",
            "Managed Inference" or "Custom Inference" =>
                row.SkillLoading is null or "alwaysInclude",
            _ => row.SkillLoading == null,
        };
        if (!validLoading)
            Error("Only agents can load skills on demand.");
    }

    private void CheckFileSource()
    {
        if (row.FromFile && row.Kind is not ("Load Text" or "Load Skill"))
            Error("File input requires Load Text or Load Skill.");
        if (row.Separator != null && (row.Kind != "Load Text" || row.Separator.Length > 256))
            Error("Load Text separators must fit within 256 characters.");
    }

    private bool ValidId()
    {
        if (!Identifier(row.Id))
            return false;
        if (row.Id == "failure" && pinned.Rows.Any(r => r.Routes.Any(e => e.Id == "failed")))
            return false;
        return row.Id is not ("input" or "vars" or "root" or "ports") && row.Id != "error";
    }

    private void CheckModel()
    {
        if (row.Skills is { Length: > 16 } || row.Skills?.Any(
            id => !catalog.Resources.Any(r => r.Type == "skill" && r.Id == id)
        ) == true)
            Error("Unknown skill or too many skills.");
        bool dynamicProvider = row.InferenceSettings?.ContainsKey("provider") == true;
        bool dynamicModel = row.InferenceSettings?.ContainsKey("model") == true;
        if (row.MaxOutputTokens is < 1)
            Error("Maximum output tokens must be positive.");
        if (row.Provider != null || dynamicProvider)
        {
            CheckProvider(dynamicProvider, dynamicModel);
        }
        else if (!dynamicModel && !catalog.Models.Any(
            m => m.Id == row.Model && ModelAllowed(m, pinned.Id)
        ))
            Error(
                catalog.Models.Count == 0
                    ? "Select a provider connection and enter a model identifier."
                    : "Model profile unavailable."
            );
    }

    private void CheckProvider(bool dynamicProvider, bool dynamicModel)
    {
        if (!dynamicProvider && row.Provider != null && !Binding.IsMatch(row.Provider))
        {
            Resource? resource = catalog.Resources.FirstOrDefault(
                r => r.Type == "provider" && r.Id == row.Provider
            );
            if (resource?.Capabilities == null)
                Error("Unknown provider connection.");
            else if (resource.Capabilities is IWorkflowResourceValidation validation
                && validation.Validate(
                    dynamicModel ? row with { Model = "{{model}}" } : row
                ) is { } message)
                Error(message);
        }
        if (row.ProviderOptions?.Count > 16)
            Error("Too many provider options.");
        CheckSettings(dynamicModel);
    }

    private void CheckSettings(bool dynamicModel)
    {
        bool invalidModel = !dynamicModel && (string.IsNullOrWhiteSpace(row.Model)
            || row.Model == "session.model" || row.Model.Length > 128);
        bool invalidBounds = row.ContextBytes is < 256 or > ExecutionLimits.MaximumContextBytes;
        if (invalidModel || invalidBounds || row.Temperature is < 0 or > 2)
            Error("Invalid model identifier or inference settings.");
    }

    private void CheckChildSessions()
    {
        foreach ((string? key, ChildSession? selection) in row.ChildSessions ?? [])
            if (
                selection == null
                || row.Tools?.Contains(key) != true
                || !catalog.TryCallable(key, out _)
                || !selection.Valid(row, pinned.Data, catalog)
            )
                Error(
                    $"Check child assignment {key}. Use one source per field, typed "
                        + "session variables and registered environments."
                );
    }

    private void CheckInvocation()
    {
        if (row.StreamResponse && (row.Provider == null && row.InferenceSettings?.ContainsKey(
            "provider"
        ) != true || !row.IsAi))
            Error("Live responses require a named provider on an Agent or Inference activity.");
        CheckChildSessions();
        if (
            row.SingleCallable
            && (row.Tools?.Length != 1 || !catalog.TryCallable(row.Tools[0], out _))
        )
            Error("Select exactly one callable workflow.");
        if (row.Kind == "Intelligent Dispatch" && row.Tools is not { Length: > 0 })
            Error("Assign at least one callable workflow.");
        if (row.Kind == "Managed Inference" && row.Tools is { Length: > 0 })
            Error("Managed Inference does not invoke tools.");
    }

    private void CheckHistory()
    {
        if (row.History && row.Kind != "Managed Agent")
            Error("Managed conversation history belongs to Managed Agent only.");
        bool managedSettings = row.InferenceSettings?.ContainsKey("skills") == true
            || row.History || row.Skills is { Length: > 0 };
        if (row.IsCustomAi && (managedSettings || row.Instructions != null || row.StreamResponse))
        {
            Error(
                "Custom activities use only their explicit Context; managed history, skills, "
                    + "instructions and text streaming are unavailable."
            );
        }
        if (row.Instructions != null
            && (row.Kind is not (
                "Managed Inference" or "Managed Agent" or "Intelligent Dispatch"
            ) || row.Instructions.Length > 8192))
        {
            Error(
                "Instructions require a managed activity or Intelligent Dispatch "
                    + "and must fit the text bound."
            );
        }
    }

    private void CheckContext()
    {
        if (pinned.Rows.Single(r => r.Id == row.Id).ContextWorkflow is { } management
            && !ValidContext(management))
            Error(
                "Select a pinned Context-to-Context callable "
                    + "and an explicit Context output outcome."
            );
    }

    private bool ValidContext(ContextWorkflowAssignment management)
    {
        if (management.Sections is { } policy && !policy.Valid())
            return false;
        if (!row.IsCustomAi || !catalog.TryCallable(
            management.Binding,
            out CallableWorkflow? manager
        ) || manager.Input.Contract is not { } managerInput)
            return false;
        return ValueSchema.Compile(ContextContract.Schema).AssignableTo(
            ValueSchema.Compile(managerInput)
        ) && manager.Outcomes?.SingleOrDefault(o => o.Id == management.Outcome) is { } terminal
            && ValueSchema.Compile(terminal.Schema).AssignableTo(
                ValueSchema.Compile(ContextContract.Schema)
            ) && management.Revision == catalog.ToolRevision(management.Binding);
    }

    private void CheckTools()
    {
        if (row.Kind == "Intelligent Dispatch" && row.Tools?.Any(
            t => !catalog.TryCallable(
            t,
            out _
        )
        ) == true)
            Error("Inference tools must be callable workflows.");
        foreach (string tool in row.Tools ?? [])
            if (!catalog.Activities[row.Kind].Fields.Contains("tools") || !catalog.HasTool(tool))
                Error($"Unavailable tool {tool}.");
    }

    private void CheckVariables()
    {
        if (
            row.Kind == "Set variable"
            && (!Identifier(row.Variable) || row.Op is not ("set" or "add"))
        )
            Error("Choose a variable and set or add.");
        if (row.VariableScope != null
            && (row.Kind != "Set variable" || row.VariableScope is not ("run" or "session")))
            Error("Choose Run or Session scope for a variable assignment.");
    }

    private void CheckCancellation()
    {
        if (row.CancellationSources is not { } subscriptions)
            return;
        bool invalidSources = subscriptions.Length > 16
            || subscriptions.Distinct().Count() != subscriptions.Length
            || subscriptions.Any(
                source => source == row.Id || !pinned.Rows.Any(
                    r => r.Id == source && r.Kind is "Cancel" or "Race"
                )
            );
        bool boundary = row.Kind is "Workflow Input" or "Return" or "Join" or "Merge";
        if (invalidSources || boundary || row.Kind is "Parallel" or "Wait for settlement")
        {
            Error(
                "Select distinct cancellation sources on cancellable activities, "
                    + "not execution boundaries or synchronisation nodes."
            );
        }
    }

    private void CheckLoop()
    {
        if (row.RepeatOutcome != null && row.Kind != "Loop")
            Error("Only Loop selects a repeat outcome.");
        if (row.Kind == "Loop")
        {
            if (row.Tools is [var bodyBinding] && catalog.TryCallable(
                bodyBinding,
                out CallableWorkflow? body
            ))
            {
                WorkflowOutcome? repeat = body.Outcomes?.SingleOrDefault(
                    o => o.Id == row.RepeatOutcome
                );
                if (repeat == null || body.Outcomes!.Length < 2 || !ValueSchema.Compile(
                    repeat.Schema
                ).AssignableTo(
                    ValueSchema.Compile(JsonSerializer.SerializeToElement(body.Input.Schema()))
                ))
                    Error(
                        "Select a repeat outcome compatible with the body input "
                            + "and at least one terminal outcome."
                    );
            }
        }
        if (row.Outcome != null && row.Kind != "Return")
            Error("Only Return selects a workflow terminal outcome.");
    }

    private void CheckComparison()
    {
        if (row.Kind == "Coalesce")
        {
            MatchCollection inputs = Binding.Matches(row.Text);
            if (inputs.Any(
                m => m.Groups[1].Value == "input"
            ) || inputs.Select(m => m.Value).Distinct().Count() < 2)
                Error(
                    "Choose at least two distinct named bindings for the combined output. "
                        + "A routed input is ambiguous here."
                );
        }
        if (row.Kind == "Condition" && row.Op is not ("equals" or "greater" or "atLeast")
            && row.Op is not ("isNull" or "isNotNull"))
            Error("Choose a comparison.");
    }

    private void CheckOutputs()
    {
        if (
            row.Schema?.Any(
                p =>
                !Identifier(p.Key) || p.Value is not ("string" or "number" or "boolean")
            ) == true
        )
            Error("Invalid structured result schema.");
        if (
            row.Kind is "Choice" or "Confirmation"
            && row.Routes.Select(r => r.Label).Distinct().Count() != row.Routes.Length
        )
            Error("Choice labels must be unique.");
        if (row.Routes.Any(e => e.Output != null) && row.Kind != "Choice")
            Error("Literal output ports require a typed Choice activity.");
    }

    private void CheckConfiguration(BlockDescriptor? extension)
    {
        if (extension != null)
        {
            if (!catalog.Grants(extension))
                Error("Required resource grant unavailable.");
            ActivityField[] fields = extension.Configuration ?? [];
            if (fields.Any(f => f.ResourceType == "tool") && catalog.SelectedTool(row) == null)
                Error("Select an available registered tool.");
            foreach ((string? key, JsonElement value) in row.Configuration ?? [])
            {
                ActivityField? field = fields.SingleOrDefault(f => f.Name == key);
                if (field == null || !field.Accepts(value))
                    Error($"Invalid configuration: {key}.");
            }
        }
        else if (row.Configuration != null)
            Error("Unexpected activity configuration.");
    }

    private string[] ExpectedPorts(BlockDescriptor? extension)
    {
        var typed = new TypedWorkflow(pinned, catalog);
        if (typed.ProjectsCallableOutcomes(row))
            return typed.DeclaredOutcomes(row).Select(o => o.Id).ToArray();
        return extension is { DynamicExits: false } ? extension.Exits : Ports(row);
    }

    private void CheckPorts(string[] ports)
    {
        if (
            ports.Length == 0
            || row.Routes.Length > 32
            || row.Routes.Select(r => r.Id).Distinct().Count() != row.Routes.Length
            || ports.Any(p => !row.Routes.Any(r => r.Id == p))
        )
            Error("Missing or duplicate exits.");
        foreach (WorkflowRoute route in row.Routes)
            if (!ValidRoute(route, ports))
                Error($"Connect exit {route.Label}.");
    }

    private bool ValidRoute(WorkflowRoute route, string[] ports)
    {
        if (route.Grants is { Length: > 128 } || route.Grants?.Any(
            g => string.IsNullOrEmpty(g) || g.Length > 192 || !g.Contains('/')
        ) == true)
            return false;
        if (!Identifier(route.Id) || string.IsNullOrWhiteSpace(route.Label))
            return false;
        if (!ports.Contains(route.Id) && route.Id is not ("failed" or "operational"))
            return false;
        return route.To == "$finish" || route.To != null && ids.Contains(route.To);
    }

    private void CheckTemplates()
    {
        foreach (
            string? template in new[]
            {
                row.Text, row.Operand, row.Provider, row.Model, row.ReasoningEffort
            }
        )
            foreach (Match match in Binding.Matches(template ?? ""))
                if (
                    match.Groups[1].Value is not ("input" or "vars")
                    && match.Groups[1].Value != "ports"
                    && !ids.Contains(match.Groups[1].Value)
                )
                    Error($"Unknown input {match.Value}.");
    }
}
