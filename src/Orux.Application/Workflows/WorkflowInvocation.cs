using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Orux.Application.Workflows;

// Callable transport carries ordinary JSON values validated by the shared schema compiler.
/// <summary>Describes the JSON value accepted or produced by a callable workflow.</summary>
/// <param name="Type">The declared type or schema wrapper kind.</param>
/// <param name="Properties">The named properties of an object value.</param>
/// <param name="Items">The schema for an array item.</param>
/// <param name="Contract">The value schema used by a schema wrapper.</param>
public sealed record CallValue(
    string Type,
    Dictionary<string, JsonElement>? Properties = null,
    CallValue? Items = null,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? Contract = null)
{
    private static readonly ConditionalWeakTable<CallValue, ValueSchema> compiled = new();
    private ValueSchema RuntimeSchema => compiled.GetValue(
        this,
        c => ValueSchema.Compile(
        c.SchemaDocument()));

    // Tool contracts may describe the supported JSON schema directly. All validation
    // still uses ValueSchema; callable workflow boundaries require the schema wrapper.
    private JsonElement SchemaDocument()
    {
        if (Type == "schema")
            return Contract ?? throw new InvalidDataException(
                "Missing value schema.");
        if (Contract != null)
            throw new InvalidDataException("Unexpected schema wrapper.");
        if (Type == "object" && Properties != null && Items == null)
            return JsonSerializer.SerializeToElement(
                new
                {
                    type = Type,
                    properties = Properties.ToDictionary(
                    p => p.Key,
                    p => p.Value.ValueKind == JsonValueKind.String
                    ? JsonSerializer.SerializeToElement(
                        new { type = p.Value.GetString() }) : p.Value),
                    required = Properties.Keys,
                    additionalProperties = false
                });
        if (Type == "array" && Items != null && Properties == null)
            return JsonSerializer.SerializeToElement(
                new { type = Type, items = Items.Schema(), maxItems = 64 });
        if (Properties != null || Items != null)
            throw new InvalidDataException("Invalid value schema.");
        return JsonSerializer.SerializeToElement(new { type = Type });
    }
    internal CallValue Pin(IReadOnlyDictionary<string, JsonElement> definitions) =>
        new("schema", Contract: ValueSchema.Compile(SchemaDocument(), definitions).Document);
    /// <summary>Indicates whether input is represented directly as an object.</summary>
    public bool ObjectParameters() => RuntimeSchema.Type == "object" && !RuntimeSchema.Nullable;
    /// <summary>Compiles the schema to check that it is valid.</summary>
    public void CheckSchema() => _ = RuntimeSchema;
    /// <summary>Checks whether a dotted property path is declared in the schema.</summary>
    public bool Exposes(string path)
    {
        ValueSchema? current = RuntimeSchema;
        foreach (string part in path.Split('.'))
            current = current?.Property(part, false);
        return current != null;
    }
    /// <summary>Returns the compiled value schema document.</summary>
    public object Schema() => RuntimeSchema.Document;
    /// <summary>Builds the parameter schema advertised to a tool provider.</summary>
    public JsonElement ToolParameters() => JsonSerializer.SerializeToElement<object>(
        ObjectParameters() ? RuntimeSchema.ProviderSchema() : new
        {
            type = "object",
            properties = new { input = RuntimeSchema.ProviderSchema() },
            required = new[] { "input" },
            additionalProperties = false,
        });

    /// <summary>Removes workflow-owned inputs from the model schema.</summary>
    public JsonElement ModelParameters(Dictionary<string, ValueBinding>? bound)
    {
        JsonElement parameters = ToolParameters();
        if (bound == null)
            return parameters;
        JsonObject schema =
            System.Text.Json.Nodes.JsonNode.Parse(parameters.GetRawText())!.AsObject();
        if (schema["enum"] != null)
            throw new InvalidDataException("Cannot project enumerated objects.");
        foreach (string key in bound.Keys)
            schema["properties"]!.AsObject().Remove(key);
        if (schema["required"] is System.Text.Json.Nodes.JsonArray required)
            for (int i = required.Count - 1; i >= 0; i--)
                if (bound.ContainsKey(required[i]!.GetValue<string>()))
                    required.RemoveAt(i);
        return JsonSerializer.SerializeToElement(schema);
    }

    /// <summary>Extracts the callable input from the tool arguments.</summary>
    public string ToolInput(JsonElement arguments)
    {
        if (ObjectParameters())
            return arguments.GetRawText();
        if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(
            "input",
            out JsonElement arg) || arguments.EnumerateObject().Count() != 1)
            throw ValueSchema.Error("arguments", "Expected exactly one input property.");
        return Encode(arg);
    }
    /// <summary>Encodes a JSON value for callable transport.</summary>
    public string Encode(JsonElement value) => value.GetRawText();
    /// <summary>Decodes a callable transport value as JSON.</summary>
    public object Decode(string value) => JsonSerializer.Deserialize<JsonElement>(value);
    /// <summary>Validates a serialized callable input against the schema.</summary>
    public void Validate(string value, Capacity? policy = null)
    {
        using JsonDocument document = JsonDocument.Parse(value);
        RuntimeSchema.Validate(document.RootElement, policy: policy);
    }
}

/// <summary>Describes a callable workflow terminal outcome.</summary>
/// <param name="Id">The stable outcome identifier.</param>
/// <param name="Label">The display label for the outcome.</param>
/// <param name="Schema">The schema for the outcome value.</param>
public sealed record WorkflowOutcome(string Id, string Label, JsonElement Schema)
{
    internal static WorkflowOutcome[] Pin(
        WorkflowOutcome[] outcomes,
        IReadOnlyDictionary<string, JsonElement> definitions)
    {
        if (outcomes.Length is < 1 or > 16 || outcomes.Any(
            o => o == null || !WorkflowDesign.Identifier(
            o.Id) || string.IsNullOrWhiteSpace(
            o.Label) || o.Label.Length > 256) ||
            outcomes.Select(o => o.Id).Distinct().Count() != outcomes.Length)
            throw new InvalidDataException(
                "Declare 1–16 unique terminal outcomes with stable IDs and labels.");
        return outcomes.Select(
            o => o with
            {
                Schema = ValueSchema.Compile(
            o.Schema,
            definitions).Document
            }).ToArray();
    }

    /// <summary>Derives a stable port identifier from the assignment and outcome.</summary>
    public static string PortId(string assignment, string outcome) =>
        Convert.ToHexStringLower(
            SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(
            new[] { assignment, outcome })));
}

/// <summary>Describes a workflow callable from another workflow or tool.</summary>
/// <param name="Description">A description of the workflow operation.</param>
/// <param name="Input">The value accepted by the workflow.</param>
/// <param name="Grants">The grants required for invocation.</param>
/// <param name="Outcomes">The declared terminal outcomes.</param>
public sealed record CallableContract(
    string Description,
    CallValue Input,
    string[] Grants,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowOutcome[]? Outcomes = null);

/// <summary>Registers a callable workflow at a specific version.</summary>
/// <param name="Name">The public callable name.</param>
/// <param name="Workflow">The workflow identifier.</param>
/// <param name="Version">The registered workflow version.</param>
/// <param name="Description">A description of the workflow operation.</param>
/// <param name="Input">The value accepted by the workflow.</param>
/// <param name="Grants">The grants required for invocation.</param>
/// <param name="Outcomes">The declared terminal outcomes.</param>
public sealed record CallableWorkflow(
    string Name,
    string Workflow,
    string Version,
    string Description,
    CallValue Input,
    string[] Grants,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowOutcome[]? Outcomes = null)
{
    internal ValueSchema OutcomeSchema(
        string? outcome) => ValueSchema.Compile(
        Outcomes?.SingleOrDefault(
        o => o.Id == outcome)?.Schema
        ?? throw new InvalidDataException("Unknown callable terminal outcome."));

    /// <summary>Validates result.</summary>
    public void ValidateResult(string? outcome, string value)
    {
        OutcomeSchema(outcome).Validate(JsonSerializer.Deserialize<JsonElement>(value));
    }

    /// <summary>Decodes the stored result.</summary>
    public object DecodeResult(string? outcome, string value)
    {
        ValidateResult(outcome, value);
        return JsonSerializer.Deserialize<JsonElement>(value);
    }

    /// <summary>Returns the result for the model.</summary>
    public object ModelResult(string? outcome, string value) =>
        JsonSerializer.SerializeToElement(new { outcome, value = DecodeResult(outcome, value) });

    /// <summary>The versioned binding used to select this callable workflow.</summary>
    [JsonIgnore]
    public string Binding => "workflow:" + Name + "@" + Version;
    /// <summary>Gets the revision.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Revision =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)));

    /// <summary>Loads and registers the configured callable workflows.</summary>
    public static void Load(Catalog catalog, string? path)
    {
        if (path == null)
            return;
        CallableWorkflow[]? entries = JsonSerializer.Deserialize<CallableWorkflow[]>(
            Skills.ReadFile(path, 65536),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            });
        if (entries == null || entries.Length > 128)
            throw new InvalidDataException("invalid_callable_catalog");
        foreach (CallableWorkflow item in entries)
            catalog.RegisterCallable(item);
    }
}

/// <summary>Bounds child workflow invocations within a run.</summary>
/// <param name="Depth">The maximum child invocation depth.</param>
/// <param name="Total">The maximum total calls.</param>
/// <param name="Outstanding">The maximum number of outstanding calls.</param>
/// <param name="Batch">The maximum number of calls in a batch.</param>
public sealed record InvocationLimits(
    int Depth = 4,
    int Total = 32,
    int Outstanding = 8,
    int Batch = 8)
{
    /// <summary>Loads and validates the limits from a configuration file.</summary>
    public static InvocationLimits Load(string path)
    {
        InvocationLimits limits =
            JsonSerializer.Deserialize<InvocationLimits>(
                Skills.ReadFile(path, 4096),
                WorkflowDesign.Json) ?? throw new InvalidDataException("missing_call_limits");
        return Validate(limits);
    }

    /// <summary>Checks that the invocation limits are within the supported bounds.</summary>
    public static InvocationLimits Validate(InvocationLimits limits)
    {
        bool invalidConcurrency = limits.Outstanding < 1 || limits.Outstanding > limits.Total
            || limits.Batch < 1 || limits.Batch > Math.Min(limits.Outstanding, 32);
        if (limits.Depth is < 1 or > 16 || limits.Total is < 1 or > 256 || invalidConcurrency)
            throw new InvalidDataException("invalid_call_limits");
        return limits;
    }
}

/// <summary>Describes a requested child workflow call.</summary>
/// <param name="Key">The call key.</param>
/// <param name="Binding">The callable workflow binding.</param>
/// <param name="Input">The serialized input value.</param>
/// <param name="Delegation">Child session selection metadata.</param>
public sealed record WorkflowCall(
    string Key,
    string Binding,
    string Input,
    JsonElement? Delegation = null)
{
    /// <summary>Derives the wait identifier for a parent occurrence and round.</summary>
    public static string WaitId(string parent, string occurrence, int round = 0) =>
        Convert.ToHexStringLower(
            SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(
            new { parent, occurrence, round })))[
            ..32];
}

/// <summary>Identifies the parent and root of a workflow invocation.</summary>
/// <param name="Root">The root run identifier.</param>
/// <param name="Parent">The parent run identifier, if any.</param>
/// <param name="Visit">The parent visit identifier, if any.</param>
/// <param name="Depth">The invocation depth.</param>
/// <param name="Span">The associated trace span, if available.</param>
public sealed record InvocationOrigin(
    string Root,
    string? Parent = null,
    string? Visit = null,
    int Depth = 0,
    string? Span = null);

/// <summary>Records a child workflow invocation and its current state.</summary>
/// <param name="Parent">The parent run identifier.</param>
/// <param name="Root">The root run identifier.</param>
/// <param name="Child">The child run identifier.</param>
/// <param name="Visit">The parent visit identifier.</param>
/// <param name="Key">The call key.</param>
/// <param name="Binding">The callable workflow binding.</param>
/// <param name="State">The current invocation state.</param>
/// <param name="Output">The serialized output, when available.</param>
public sealed record Invocation(
    string Parent,
    string Root,
    string Child,
    string Visit,
    string Key,
    string Binding,
    string State,
    string? Output)
{
    /// <summary>Indicates whether the child output failed validation.</summary>
    [JsonIgnore]
    public bool InvalidOutput { get; init; }
    /// <summary>Gets the operational.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public OperationalValue<JsonElement>? Operational { get; init; }
    /// <summary>The terminal outcome reported by the child, if available.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Outcome { get; init; }
}

/// <summary>Tracks child calls and their parent workflow continuations.</summary>
public interface IWorkflowInvocations
{
    /// <summary>Checks whether the parent has any child calls.</summary>
    bool HasCalls(string parent);
    /// <summary>Checks for unsettled children of the parent run.</summary>
    bool HasUnsettledChildren(string parent);
    /// <summary>Checks for unsettled children of a specific parent visit.</summary>
    bool HasUnsettledChildren(string parent, string visit);
    /// <summary>Checks whether the run belongs to a child invocation.</summary>
    bool IsChild(string run);
    /// <summary>Begins a batch of child calls for the parent visit and bookmark.</summary>
    IReadOnlyList<Invocation> BeginCalls(
        string parent,
        string visit,
        string bookmark,
        IReadOnlyList<WorkflowCall> calls,
        bool tools = false);
    /// <summary>Consumes the invocation results for a parent visit.</summary>
    IReadOnlyList<Invocation> Consume(string parent, string visit);
    /// <summary>Checks whether the parent visit is waiting for child calls.</summary>
    bool Waiting(string parent, string visit);
    /// <summary>Checks whether the visit is waiting on the supplied bookmark.</summary>
    bool MatchesBookmark(string parent, string visit, string bookmark);
    /// <summary>Checks whether the parent visit can resume.</summary>
    bool Ready(string parent, string visit);
}
