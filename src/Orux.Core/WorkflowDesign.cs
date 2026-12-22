using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using static Orux.Core.NativeWorkflow;
using static Orux.Core.WorkflowDesign;

namespace Orux.Core;

/// <summary>Validates activity settings specific to a catalog resource.</summary>
public interface IWorkflowResourceValidation
{
    /// <summary>Returns a validation error for the row, or null if it is valid.</summary>
    string? Validate(WorkflowRow row);
}

// A literal output belongs to its stable execution outcome, never its display label.
/// <summary>Associates a literal output with a stable execution outcome.</summary>
/// <param name="Schema">The schema that describes the output.</param>
/// <param name="Value">The literal output value.</param>
public sealed record WorkflowPortValue(JsonElement Schema, JsonElement Value);

/// <summary>Connects an activity outcome to a workflow destination.</summary>
/// <param name="Id">The stable outcome identifier.</param>
/// <param name="Label">The display label for the outcome.</param>
/// <param name="To">The destination activity or the workflow exit.</param>
/// <param name="Grants">Optional resource grants carried along the route.</param>
/// <param name="Output">Optional literal output produced along the route.</param>
public sealed record WorkflowRoute(
    string Id,
    string Label,
    string? To,
    [property: System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    )]
    string[]? Grants = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] WorkflowPortValue? Output = null
);

/// <summary>Selects a callable workflow that transforms Context.</summary>
/// <param name="Binding">The callable workflow binding.</param>
/// <param name="Outcome">The outcome that provides the resulting Context.</param>
/// <param name="Revision">The pinned revision of the callable workflow.</param>
public sealed record ContextWorkflowAssignment(
    string Binding,
    string Outcome,
    string? Revision = null
)
{
    /// <summary>Gets the optional brain section policy for the supplied context manager.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ContextSections? Sections { get; init; }
}

/// <summary>Defines how a workflow assigns a session to a child invocation.</summary>
public sealed record ChildSession(
    string Name,
    string? Environment = null,
    string? Directory = null,
    bool ReadOnly = false,
    string? DirectoryVariable = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Select = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string[]? Environments = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? NameVariable = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? EnvironmentVariable = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? ReadOnlyVariable = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        bool Delegate = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        bool InheritEnvironment = false
)
{
    internal bool Valid(WorkflowRow row, WorkflowData? data, Catalog catalog)
    {
        bool Variable(string? name, string type = "string") =>
            name == null
            || data?.Variables.Any(
                v =>
                v.Scope == "session" && v.Name == name && ValueSchema.Compile(v.Schema).Type == type
            ) == true;
        if (!ValidSelection(row) || !ValidEnvironment(catalog) || !ValidName())
            return false;
        if (ConflictingSource("directory", Directory != null, DirectoryVariable)
            || ConflictingSource("readOnly", ReadOnly, ReadOnlyVariable))
            return false;
        return Variable(NameVariable)
            && Variable(DirectoryVariable)
            && Variable(EnvironmentVariable)
            && Variable(ReadOnlyVariable, "boolean");
    }

    private bool Selected(string key) => Select?.Contains(key) == true;

    private bool ValidSelection(WorkflowRow row)
    {
        if (Delegate && row.Kind is not ("Managed Agent" or "Custom Agent"))
            return false;
        if (Select == null)
            return true;
        if (row.Kind is not ("Managed Agent" or "Custom Agent" or "Intelligent Dispatch"))
            return false;
        return Select.Length > 0 && Select.Distinct().Count() == Select.Length
            && Select.All(key => key is "name" or "directory" or "readOnly" or "environment");
    }

    private bool ConflictingSource(string key, bool fixedValue, string? variable)
    {
        if (Selected(key))
            return fixedValue || variable != null;
        return fixedValue && variable != null;
    }

    private bool ValidName()
    {
        if (Selected("name") || NameVariable != null)
            return string.IsNullOrEmpty(Name) && !ConflictingSource("name", false, NameVariable);
        return WorkflowDesign.Identifier(Name);
    }

    private bool ValidEnvironment(Catalog catalog)
    {
        bool Available(string id) =>
            catalog.Resources.Any(r => r.Type == "environment" && r.Id == id);

        if (InheritEnvironment)
            return !Selected("environment") && EnvironmentVariable == null
                && Environment == null && Environments == null;
        if (Selected("environment") || EnvironmentVariable != null)
        {
            if (ConflictingSource("environment", Environment != null, EnvironmentVariable))
                return false;
            return Environments is { Length: > 0 } && Environments.All(Available);
        }
        if (Environments != null)
            return false;
        if (Environment != null)
            return Available(Environment);
        return ValidWithoutEnvironment();
    }

    private bool ValidWithoutEnvironment()
    {
        bool directory = Selected("directory") || Directory != null || DirectoryVariable != null;
        return !directory && !Selected("readOnly") && ReadOnlyVariable == null;
    }

    internal ChildSession Resolve(JsonElement? metadata)
    {
        if (Select == null && metadata == null)
            return this;
        if (
            Select == null
            || metadata is not { ValueKind: JsonValueKind.Object } values
            || values.EnumerateObject().Count() != Select.Length
            || Select.Any(k => !values.TryGetProperty(k, out _))
        )
            throw new InvalidDataException("invalid_delegation");
        string Text(string key) =>
            values.GetProperty(key) is { ValueKind: JsonValueKind.String } field
                ? field.GetString()!
                : throw new InvalidDataException("invalid_delegation");
        string? environment = Environment;
        if (Select.Contains("environment"))
        {
            environment = Text("environment");
            if (Environments?.Contains(environment) != true)
                throw new InvalidDataException("invalid_child_environment");
        }
        return this with
        {
            Name = Select.Contains("name") ? Text("name") : Name,
            Directory = Select.Contains("directory") ? Text("directory") : Directory,
            ReadOnly =
                ReadOnly
                || Select.Contains("readOnly") && values.GetProperty("readOnly").GetBoolean(),
            Environment = environment,
        };
    }
}

/// <summary>Describes a workflow activity and its outgoing routes.</summary>
/// <param name="Id">The activity identifier.</param>
/// <param name="Title">The display name of the activity.</param>
/// <param name="Kind">The activity type.</param>
/// <param name="Text">The primary text or template for the activity.</param>
/// <param name="Routes">The routes from the activity.</param>
/// <param name="Model">The model alias or identifier.</param>
/// <param name="Tools">The tool and callable workflow bindings.</param>
/// <param name="Variable">The variable selected by the activity.</param>
/// <param name="Op">The selected operation or comparison.</param>
/// <param name="Operand">The textual operand.</param>
/// <param name="History">Whether managed conversation history is enabled.</param>
/// <param name="Schema">The fields required in a structured result.</param>
/// <param name="Configuration">Additional activity configuration fields.</param>
/// <param name="Provider">The provider connection identifier.</param>
/// <param name="MaxOutputTokens">The maximum number of generated tokens.</param>
/// <param name="ContextBytes">The byte limit for input context.</param>
/// <param name="ReasoningEffort">The requested reasoning effort.</param>
/// <param name="Temperature">The requested sampling temperature.</param>
/// <param name="Skills">The skill bindings used by the activity.</param>
/// <param name="ProviderOptions">Provider-specific model options.</param>
/// <param name="VariableScope">The scope of a variable assignment.</param>
/// <param name="StreamResponse">Whether live model output is enabled.</param>
/// <param name="Value">The primary typed input binding.</param>
/// <param name="Right">The right-hand typed operand.</param>
/// <param name="ResponseSchema">The schema for the activity response.</param>
/// <param name="ToolContract">The pinned contract for a selected tool.</param>
/// <param name="ToolRevisions">Pinned revisions keyed by tool binding.</param>
/// <param name="InferenceSettings">Typed bindings for model settings.</param>
/// <param name="ToolArguments">Workflow-owned argument bindings keyed by tool binding.</param>
/// <param name="Outcome">The terminal outcome selected by Return.</param>
/// <param name="ToolAssignmentIds">Stable outcome IDs keyed by tool binding.</param>
/// <param name="CancellationSources">Activities that can cancel this activity.</param>
/// <param name="RepeatOutcome">The callable outcome that repeats a Loop.</param>
/// <param name="RecoveryInput">The input binding used during recovery.</param>
/// <param name="ContextWorkflow">The callable used to transform Context.</param>
/// <param name="Instructions">Managed model instructions for the activity.</param>
/// <param name="ChildSessions">Child session assignments by callable binding.</param>
/// <param name="SkillLoading">How an agent receives skill instructions.</param>
/// <param name="FromFile">Read paths relative to the session directory.</param>
/// <param name="BrainShell">Offer Shell when the activation permits commands.</param>
/// <param name="Separator">Text inserted between matching files.</param>
public sealed record WorkflowRow(
    string Id,
    string Title,
    string Kind,
    string Text,
    WorkflowRoute[] Routes,
    string Model = "default",
    string[]? Tools = null,
    string? Variable = null,
    string? Op = null,
    string? Operand = null,
    bool History = false,
    Dictionary<string, string>? Schema = null,
    [property: System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    )]
    Dictionary<string, JsonElement>? Configuration = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Provider = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] int? MaxOutputTokens = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] int? ContextBytes = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] string? ReasoningEffort = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] float? Temperature = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Skills = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] Dictionary<string, JsonElement>? ProviderOptions = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] string? VariableScope = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingDefault
    )] bool StreamResponse = false,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] ValueBinding? Value = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] ValueBinding? Right = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] JsonElement? ResponseSchema = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] PinnedToolContract? ToolContract = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] Dictionary<string, string>? ToolRevisions = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] Dictionary<string, ValueBinding>? InferenceSettings = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] Dictionary<string, Dictionary<string, ValueBinding>>? ToolArguments = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Outcome = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Dictionary<string, string>? ToolAssignmentIds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string[]? CancellationSources = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? RepeatOutcome = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        ValueBinding? RecoveryInput = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        ContextWorkflowAssignment? ContextWorkflow = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Instructions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Dictionary<string, ChildSession>? ChildSessions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? SkillLoading = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        bool FromFile = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Separator = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        bool BrainShell = false
)
{
    internal bool SingleCallable => Kind is "Call workflow" or "Delegate workflow" or "Loop";

    /// <summary>Gets whether the activity invokes a model.</summary>
    [JsonIgnore]
    public bool IsAi =>
        Kind is "Managed Agent" or "Managed Inference" or "Intelligent Dispatch" || IsCustomAi;

    /// <summary>Indicates whether the activity needs a native operation.</summary>
    [JsonIgnore]
    public bool HasOperation =>
        IsCustomAi || CancellationSources is { Length: > 0 } || ToolContract?.Background == true;

    /// <summary>Gets whether the activity uses an explicit custom model Context.</summary>
    [JsonIgnore]
    public bool IsCustomAi => Kind is "Custom Agent" or "Custom Inference";

    /// <summary>Adds selectable delegation fields to the tool schema.</summary>
    public JsonElement CallableParameters(string binding, CallValue input)
    {
        JsonElement parameters = input.ModelParameters(ArgumentsFor(binding));
        if (ChildSessions?.GetValueOrDefault(binding) is not { Select: { } keys } selection)
            return parameters;
        var properties = new Dictionary<string, object> { ["arguments"] = parameters };
        foreach (string key in keys)
            properties[key] = key switch
            {
                "environment" => new { type = "string", @enum = selection.Environments },
                "readOnly" => new { type = "boolean" },
                _ => new { type = "string" },
            };
        return JsonSerializer.SerializeToElement(
            new
            {
                type = "object",
                properties,
                required = properties.Keys,
                additionalProperties = false,
            }
        );
    }

    /// <summary>Extracts delegation metadata from callable arguments.</summary>
    public JsonElement? SeparateDelegation(string binding, ref JsonElement arguments)
    {
        if (ChildSessions?.GetValueOrDefault(binding)?.Select == null)
            return null;
        Dictionary<string, JsonElement>? fields =
            arguments.Deserialize<Dictionary<string, JsonElement>>();
        if (
            fields == null
            || !fields.Remove("arguments", out arguments)
            || arguments.ValueKind != JsonValueKind.Object
        )
            throw ValueSchema.Error("arguments", "Expected separate callable arguments.");
        return JsonSerializer.SerializeToElement(
            fields.OrderBy(f => f.Key, StringComparer.Ordinal).ToDictionary()
        );
    }

    /// <summary>Gets the workflow-owned argument bindings for a tool.</summary>
    public Dictionary<string, ValueBinding>? ArgumentsFor(string binding) =>
        ToolArguments?.GetValueOrDefault(binding);

    // Publication inspects every binding. Runtime selection remains lazy.
    internal IEnumerable<ValueBinding> Bindings()
    {
        if (Value != null)
            yield return Value;
        else if (WorkflowDesign.Human(Kind))
            yield return new("template", JsonSerializer.SerializeToElement(Text));
        if (Right != null)
            yield return Right;
        if (RecoveryInput != null)
            yield return RecoveryInput;
        foreach (ValueBinding binding in InferenceSettings?.Values
            ?? Enumerable.Empty<ValueBinding>())
            yield return binding;
        foreach (Dictionary<string, ValueBinding> arguments in ToolArguments?.Values
            ?? Enumerable.Empty<Dictionary<string, ValueBinding>>())
        {
            foreach (ValueBinding binding in arguments.Values)
                yield return binding;
        }
    }

    internal string VariableKey() =>
        (VariableScope == "session" ? "vars.session." : "vars.") + Variable;
}

/// <summary>Describes a workflow graph and its execution contracts.</summary>
/// <param name="Id">The workflow identifier.</param>
/// <param name="Title">The display name of the workflow.</param>
/// <param name="Start">The identifier of the entry activity.</param>
/// <param name="Rows">The activities in the graph.</param>
/// <param name="Callable">The workflow input and terminal outcome contract.</param>
/// <param name="LocalTypes">Type schemas declared by the workflow.</param>
/// <param name="Data">The typed data configuration.</param>
/// <param name="TypeDependencies">The pinned revisions of referenced type schemas.</param>
/// <param name="Scheduling">The scheduling contract selected for this workflow.</param>
public sealed record WorkflowDesign(
    string Id,
    string Title,
    string Start,
    WorkflowRow[] Rows,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] CallableContract? Callable = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] Dictionary<string, JsonElement>? LocalTypes = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] WorkflowData? Data = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] string[]? TypeDependencies = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull
    )] string? Scheduling = null
)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    internal static readonly Regex Binding = new(
        @"\{\{([\w-]+)(?:\.([\w.-]+))?\}\}",
        RegexOptions.CultureInvariant
    );

    /// <summary>Gets the activity at the workflow entry.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public WorkflowRow Entry => Rows.First(r => r.Id == Start);

    internal static bool Identifier(string? id) =>
        id is { Length: > 0 and <= 64 }
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    /// <summary>Gets whether the workflow uses explicit scheduling.</summary>
    [JsonIgnore]
    public bool UsesExplicitScheduling => Scheduling == "explicit";

    /// <summary>Gets whether the workflow declares an explicit entry or exit.</summary>
    [JsonIgnore]
    public bool HasExplicitBoundary => Rows.Any(r => r.Kind is "Workflow Input" or "Return");

    /// <summary>Indicates whether an activity kind requests human input.</summary>
    public static bool Human(string kind) => kind is "Text input" or "Choice" or "Confirmation";

    /// <summary>Returns the outcome ports declared for the activity.</summary>
    public static string[] Ports(WorkflowRow row) =>
        row.Kind switch
        {
            "Condition" => ["true", "false"],
            "Confirmation" => ["approve", "reject"],
            "Choice" or "Parallel" or "Race" => row
                .Routes.Where(r => r.Id is not ("failed" or "operational"))
                .Select(r => r.Id)
                .ToArray(),
            _ => ["done"],
        };

    internal WorkflowDesign PinTypes(Catalog catalog)
    {
        if (Data == null && LocalTypes == null && Callable?.Input?.Contract == null)
            return this;
        IReadOnlyList<TypeRevision> types = catalog.Types;
        Dictionary<string, JsonElement> definitions = NamedTypes.Definitions(types, LocalTypes);
        IEnumerable<JsonElement> schemas = ReferencedSchemas();
        string[] pins = NamedTypes.Dependencies(
            types,
            schemas.Where(s => s.ValueKind != JsonValueKind.Undefined)
        ).Concat(TypeDependencies ?? []).Distinct().Order(StringComparer.Ordinal).ToArray();
        return this with
        {
            TypeDependencies = pins.Length == 0 ? null : pins,
            Data = Data?.Pin(definitions),
            Rows = Rows.Select(r => PinRow(r, catalog, definitions)).ToArray(),
            LocalTypes = LocalTypes?.ToDictionary(
                p => p.Key,
                p => ValueSchema.Compile(p.Value, definitions).Document
            ),
            Callable = PinCallable(definitions),
        };
    }

    private IEnumerable<JsonElement> ReferencedSchemas()
    {
        IEnumerable<JsonElement> variables = Data?.Variables?.Where(
            v => v != null
        ).Select(v => v.Schema) ?? [];
        IEnumerable<JsonElement> outcomes = Callable?.Outcomes?.Where(
            o => o != null
        ).Select(o => o.Schema) ?? [];
        return (LocalTypes?.Values.AsEnumerable() ?? [])
            .Concat(variables)
            .Concat(
                Rows.Select(r => r.ResponseSchema).Append(Callable?.Input?.Contract)
                    .OfType<JsonElement>()
            )
            .Concat(outcomes)
            .Concat(RouteSchemas());
    }

    private IEnumerable<JsonElement> RouteSchemas() =>
        Rows.SelectMany(r => r.Routes ?? [])
            .Where(e => e.Output != null)
            .Select(e => e.Output!.Schema);

    private WorkflowRow PinRow(
        WorkflowRow r,
        Catalog catalog,
        Dictionary<string, JsonElement> definitions
    ) => r with
    {
        Routes = r.Routes.Select(
            e => e with
            {
                Output = e.Output is { } port
                    ? port with
                    {
                        Schema = ValueSchema.Compile(port.Schema, definitions).Document,
                    }
                            : null,
            }
        ).ToArray(),
        ResponseSchema = r.ResponseSchema is { } schema
            ? ValueSchema.Compile(schema, definitions).Document
            : null,
        ContextWorkflow = r.ContextWorkflow is { } manager
            ? manager with
            {
                Revision = manager.Revision ?? catalog.ToolRevision(manager.Binding),
            }
            : null,
        ToolContract = Data == null ? null : r.ToolContract ?? catalog.PinTool(r),
        ToolRevisions = PinTools(r, catalog),
    };

    private Dictionary<string, string>? PinTools(WorkflowRow r, Catalog catalog) =>
        Data == null || r.Tools is not { Length: > 0 }
            ? null
            : r.ToolRevisions ?? r.Tools.Distinct().ToDictionary(
                key => key,
                key => catalog.ToolRevision(key)
                    ?? throw new InvalidDataException("Unknown tool revision.")
            );

    private CallableContract? PinCallable(Dictionary<string, JsonElement> definitions)
    {
        if (Callable == null)
            return null;
        return Callable with
        {
            Input =
                Callable.Input?.Pin(definitions)
                ?? throw new InvalidDataException("Missing callable input."),
            Outcomes =
                Callable.Outcomes == null
                    ? null
                    : WorkflowOutcome.Pin(Callable.Outcomes, definitions),
        };
    }

    /// <summary>Validates the workflow against the catalog and returns the errors.</summary>
    public string[] Check(Catalog catalog) => new WorkflowValidation(this, catalog).Check();

    internal static bool ModelAllowed(ModelChoice m, string id) =>
        m.Workflows.Contains(id)
        || (m.Id is "default" or "review" && m.Workflows.Contains("agent"));

    internal const int DefinitionBytes = 32768;

    internal string Native(Catalog catalog)
    {
        // Keep existing hashes. Compact only definitions that could never be published.
        string definition = SerializeGraph(catalog, Json);
        return System.Text.Encoding.UTF8.GetByteCount(definition) <= DefinitionBytes
            ? definition : SerializeGraph(catalog, FileJson);
    }

    private string SerializeGraph(Catalog catalog, JsonSerializerOptions format)
    {
        WorkflowDesign pinned = PinTypes(catalog);
        IEnumerable<JsonObject> activities = pinned.Rows.Select(
            row => ActivityNode(row, catalog, format)
        );
        var flow = ControlFlow.For(this);
        var connections = Rows.SelectMany(
            row =>
            flow.Routes(row).Where(r => r.To != "$finish")
                .Select(
                    r => new
                    {
                        source = new { activity = row.Id, port = r.Id },
                        target = new { activity = r.To, port = "In" },
                    }
                )
        );
        string body = JsonSerializer.Serialize(
            new
            {
                definitionId = Id,
                name = Title,
                version = 1,
                root = new
                {
                    id = "root",
                    type = "Elsa.Flowchart",
                    version = 1,
                    start = Start,
                    activities,
                    connections,
                },
            },
            Json
        );
        if (Callable == null && LocalTypes == null && Data == null)
            return body;
        JsonObject native = JsonNode.Parse(body)!.AsObject();
        var custom = new JsonObject();
        if (Scheduling != null)
            custom["oruxScheduling"] = Scheduling;
        if (Callable != null)
            custom["oruxCallable"] = JsonSerializer.SerializeToNode(
            pinned.Callable,
            Json
        );
        if (LocalTypes != null)
            custom["oruxLocalTypes"] = JsonSerializer.SerializeToNode(
            pinned.LocalTypes,
            Json
        );
        if (Data != null)
            custom["oruxData"] = JsonSerializer.SerializeToNode(pinned.Data, Json);
        if (pinned.TypeDependencies != null)
            custom["oruxTypeDependencies"] = JsonSerializer.SerializeToNode(
            pinned.TypeDependencies
        );
        native["customProperties"] = custom;
        return native.ToJsonString(format);
    }

    private static readonly JsonSerializerOptions FileJson = new(Json)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private JsonObject ActivityNode(
        WorkflowRow row,
        Catalog catalog,
        JsonSerializerOptions format
    )
    {
        BlockDescriptor descriptor = catalog.Activities[row.Kind];
        WorkflowRow projected = row with
        {
            Routes = row
                .Routes.Select(r => r with { To = r.To == "$finish" ? "$finish" : null })
                .ToArray(),
        };
        JsonObject node = JsonSerializer.SerializeToNode(
            new
            {
                id = row.Id,
                type = descriptor.NativeType,
                version = descriptor.Version,
                settings = new
                {
                    typeName = "String",
                    expression = new
                    {
                        type = "Literal",
                        value = JsonSerializer.Serialize(projected, format),
                    },
                },
            },
            Json
        )!.AsObject();
        if (row.Kind == "Loop")
            node["iterations"] = LoopNative(row);
        if (UsesExplicitScheduling && row.HasOperation)
            node["operation"] = OperationNative(row);
        if (UsesExplicitScheduling)
            node["customProperties"] = new JsonObject
            {
                ["mergeMode"] = row.Kind == "Join" ? "Merge" : "Cascade",
            };
        foreach (ActivityField field in descriptor.Configuration ?? [])
            if (field.Included(row))
                node[field.Name] = Literal(
                    field.Type,
                    row.Configuration?.GetValueOrDefault(field.Name, field.Default) ?? field.Default
                );
        return node;
    }

    internal static CallableContract? ReadContract(JsonElement def)
    {
        if (!def.TryGetProperty("customProperties", out JsonElement properties))
            return null;
        Fields.Object(
            properties,
            "oruxCallable",
            "oruxLocalTypes",
            "oruxData",
            "oruxTypeDependencies",
            "oruxScheduling"
        );
        if (!properties.TryGetProperty("oruxCallable", out _))
            return null;
        return properties.GetProperty("oruxCallable").Deserialize<CallableContract>(
            Json
        ) ?? throw new InvalidDataException("invalid_callable");
    }

    internal static WorkflowDesign Read(JsonElement def, Catalog catalog) =>
        NativeWorkflow.Read(def, catalog);
}

internal static class NativeWorkflow
{
    internal static JsonNode OperationNative(WorkflowRow row) => JsonSerializer.SerializeToNode(
        new
        {
            id = row.Id + "__operation",
            type = "Orux.AsyncOperationBlock",
            version = 1,
            runAsynchronously = true,
        }
    )!;

    internal static JsonNode LoopNative(WorkflowRow row) => JsonSerializer.SerializeToNode(
        new
        {
            id = row.Id + "__while",
            type = "Elsa.While",
            version = 1,
            condition = new
            {
                typeName = "Boolean",
                expression = new { type = "OruxLoopContinue" },
            },
            body = new
            {
                id = row.Id + "__iteration",
                type = "Orux.LoopIterationBlock",
                version = 1,
            },
        }
    )!;

    internal static JsonNode Literal(
        string typeName,
        JsonElement value
    ) => JsonSerializer.SerializeToNode(
        new
        {
            typeName,
            expression = new { type = "Literal", value }
        }
    )!;

    internal static WorkflowDesign Read(JsonElement def, Catalog catalog)
    {
        JsonElement root = def.GetProperty("root");
        Fields.Object(def, "definitionId", "name", "version", "root", "customProperties");
        Fields.Object(root, "id", "type", "version", "start", "activities", "connections");
        if (Fields.Number(root, "version", 1) != 1 || root.GetProperty("id").GetString() != "root")
            throw new InvalidDataException("Unsupported flowchart root.");
        JsonElement[] connections = root.GetProperty("connections").EnumerateArray().ToArray();
        HashSet<(string, string)> used = ValidateConnections(connections);
        WorkflowRow[] rows = root.GetProperty("activities")
            .EnumerateArray()
            .Select(activity => ReadRow(activity, catalog, connections, used))
            .ToArray();
        WorkflowDesign graph = ReadGraph(def, root, rows);
        CheckScheduling(root, graph);
        CheckSchemas(graph, catalog);
        CheckConnections(graph, used, connections);
        return graph;
    }

    private static HashSet<(string, string)> ValidateConnections(JsonElement[] connections)
    {
        var used = new HashSet<(string, string)>();
        foreach (JsonElement edge in connections)
        {
            Fields.Object(edge, "source", "target");
            JsonElement src = edge.GetProperty("source");
            JsonElement dest = edge.GetProperty("target");
            Fields.Object(src, "activity", "port");
            Fields.Object(dest, "activity", "port");
            if (
                dest.GetProperty("port").GetString() != "In"
                || !used.Add(
                    (src.GetProperty("activity").GetString()!, src.GetProperty("port").GetString()!)
                )
            )
                throw new InvalidDataException("Invalid or duplicate connection.");
        }
        return used;
    }

    private static WorkflowRow ReadRow(
        JsonElement activity,
        Catalog catalog,
        JsonElement[] connections,
        HashSet<(string, string)> used
    )
    {
        string type = activity.GetProperty("type").GetString()!;
        BlockDescriptor? descriptor = catalog.ActivityTypes.GetValueOrDefault(type);
        Fields.Object(
            activity,
            [
                "id", "type", "version", "settings", "customProperties", "operation",
                .. (descriptor?.Kind == "Loop" ? new[] { "iterations" } : []),
                .. (descriptor?.Configuration ?? []).Select(f => f.Name),
            ]
        );
        JsonElement settings = activity.GetProperty("settings");
        Fields.Object(settings, "typeName", "expression");
        Fields.Object(settings.GetProperty("expression"), "type", "value");
        if (
            Fields.Number(activity, "version", 1) != (descriptor?.Version ?? 1)
            || settings.GetProperty("typeName").GetString() != "String"
        )
            throw new InvalidDataException("Unsupported block settings.");
        if (descriptor == null)
            throw new InvalidDataException("Unsupported graph activity.");
        JsonElement expr = activity.GetProperty("settings").GetProperty("expression");
        if (expr.GetProperty("type").GetString() != "Literal")
            throw new InvalidDataException("Expected literal block settings.");
        WorkflowRow row = JsonSerializer.Deserialize<WorkflowRow>(
            expr.GetProperty("value").GetString()!,
            Json
        )!;
        CheckOperation(activity, row, descriptor);
        return row with
        {
            Routes = row.Routes.Select(r => Resolve(row, r, connections, used)).ToArray(),
        };
    }

    private static void ValidateNativeOperation(JsonElement activity, WorkflowRow row)
    {
        if (!activity.TryGetProperty("operation", out JsonElement operation))
        {
            if (row.ToolContract?.Background == true)
                throw new InvalidDataException("Missing native background operation.");
            return;
        }
        if (!row.HasOperation || !JsonNode.DeepEquals(
            JsonNode.Parse(operation.GetRawText()),
            OperationNative(row)
        ))
            throw new InvalidDataException("Native operation differs from the pinned contract.");
    }

    private static void CheckOperation(
        JsonElement activity,
        WorkflowRow row,
        BlockDescriptor descriptor
    )
    {
        ValidateNativeOperation(activity, row);
        if (row.Kind == "Loop" && (!activity.TryGetProperty(
            "iterations",
            out JsonElement iterations
        ) || !JsonNode.DeepEquals(
            JsonNode.Parse(iterations.GetRawText()),
            LoopNative(row)
        )))
            throw new InvalidDataException(
                "Native Loop semantics differ from the pinned contract."
            );
        if (descriptor.Kind != row.Kind)
            throw new InvalidDataException("Activity type mismatch.");
        foreach (ActivityField field in descriptor.Configuration ?? [])
        {
            if (!field.Included(row))
            {
                if (activity.TryGetProperty(field.Name, out _))
                    throw new InvalidDataException("Unexpected activity configuration.");
                continue;
            }
            JsonElement value = row.Configuration?.GetValueOrDefault(
                field.Name,
                field.Default
            ) ?? field.Default;
            var stored = JsonNode.Parse(activity.GetProperty(field.Name).GetRawText());
            if (!JsonNode.DeepEquals(stored, Literal(field.Type, value)))
                throw new InvalidDataException("Activity configuration mismatch.");
        }
        if (row.Id != activity.GetProperty("id").GetString())
            throw new InvalidDataException("Block ID mismatch.");
    }

    private static WorkflowRoute Resolve(
        WorkflowRow row,
        WorkflowRoute r,
        JsonElement[] connections,
        HashSet<(string, string)> used
    )
    {
        JsonElement[] matches = connections
            .Where(
                c =>
                c.GetProperty("source").GetProperty("activity").GetString()
                    == row.Id
                && c.GetProperty("source").GetProperty("port").GetString()
                    == r.Id
            )
            .ToArray();
        if (
            matches.Length != 0 && r.To != null
            || matches.Length == 0 && r.To != "$finish"
        )
            throw new InvalidDataException("Exit does not match its connection.");
        used.Remove((row.Id, r.Id));
        return matches.Length == 0
            ? r
            : r with
            {
                To = matches
                    .Single()
                    .GetProperty("target")
                    .GetProperty("activity")
                    .GetString(),
            };
    }

    private static WorkflowDesign ReadGraph(
        JsonElement def,
        JsonElement root,
        WorkflowRow[] rows
    ) => new(
            def.GetProperty("definitionId").GetString()!,
            def.GetProperty("name").GetString()!,
            root.GetProperty("start").GetString()!,
            rows,
            ReadContract(def),
            def.TryGetProperty(
                "customProperties",
                out JsonElement custom
            ) && custom.TryGetProperty(
                "oruxLocalTypes",
                out JsonElement types
            )
                ? types.Deserialize<Dictionary<string, JsonElement>>(Json) : null,
            custom.ValueKind == JsonValueKind.Object && custom.TryGetProperty(
                "oruxData",
                out JsonElement data
            ) ? data.Deserialize<WorkflowData>(Json) : null,
            custom.ValueKind == JsonValueKind.Object && custom.TryGetProperty(
                "oruxTypeDependencies",
                out JsonElement deps
            ) ? deps.Deserialize<string[]>() : null,
            custom.ValueKind == JsonValueKind.Object && custom.TryGetProperty(
                "oruxScheduling",
                out JsonElement scheduling
            ) ? scheduling.GetString() : null
        );

    private static void CheckScheduling(JsonElement root, WorkflowDesign graph)
    {
        foreach (JsonElement activity in root.GetProperty("activities").EnumerateArray())
        {
            WorkflowRow row = graph.Rows.Single(
                r => r.Id == activity.GetProperty("id").GetString()
            );
            bool hasMetadata =
                activity.TryGetProperty("customProperties", out JsonElement metadata);
            if (graph.UsesExplicitScheduling)
            {
                if (!hasMetadata)
                    throw new InvalidDataException("Missing pinned merge semantics.");
                Fields.Object(metadata, "mergeMode");
                if (Fields.Text(
                    metadata,
                    "mergeMode",
                    16
                ) != (row.Kind == "Join" ? "Merge" : "Cascade"))
                    throw new InvalidDataException(
                        "Activity merge semantics differ from the scheduling contract."
                    );
            }
            else if (hasMetadata)
                throw new InvalidDataException("Unexpected activity scheduling metadata.");
        }
    }

    private static void CheckSchemas(WorkflowDesign graph, Catalog catalog)
    {
        // Only drafts may depend on a mutable catalogue alias. Imported native definitions
        // already have a content hash, so all their schemas must be self-contained.
        foreach (JsonElement schema in graph.LocalTypes?.Values ?? Enumerable.Empty<JsonElement>())
            ValueSchema.Compile(schema);
        if (graph.Data == null)
            return;
        graph.Data.Pin(new Dictionary<string, JsonElement>());
        foreach (WorkflowRow? row in graph.Rows)
        {
            if (row.ResponseSchema is { } response)
                ValueSchema.Compile(response);
            if (row.ContextWorkflow is { Revision: null })
                throw new InvalidDataException("Missing Context workflow revision.");
            if (row.Tools is { Length: > 0 } && row.ToolRevisions == null)
                throw new InvalidDataException("Missing tool revisions.");
            if (catalog.SelectedTool(row) != null && row.ToolContract == null)
                throw new InvalidDataException("Typed tool invocation needs a pinned contract.");
        }
    }

    private static void CheckConnections(
        WorkflowDesign graph,
        HashSet<(string, string)> used,
        JsonElement[] connections
    )
    {
        if (graph.UsesExplicitScheduling)
            foreach ((string? source, WorkflowRoute? route) in ControlFlow.For(graph).Derived)
            {
                if (route.To == ControlFlow.Exit)
                    continue;
                if (!used.Remove((source, route.Id)) || !connections.Any(
                    edge =>
                    edge.GetProperty("source").GetProperty("activity").GetString() == source &&
                    edge.GetProperty("source").GetProperty("port").GetString() == route.Id &&
                    edge.GetProperty("target").GetProperty("activity").GetString() == route.To
                ))
                    throw new InvalidDataException(
                        $"Invalid inferred operational continuation from {source}."
                    );
            }
        if (used.Count != 0)
            throw new InvalidDataException("Connection refers to an unknown exit.");
    }
}
