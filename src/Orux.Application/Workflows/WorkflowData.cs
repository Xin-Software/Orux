using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Application.Workflows;

/// <summary>Looks up an operational value.</summary>
public delegate OperationalValue<JsonElement>? OperationalLookup(string identity);

/// <summary>Declares a typed variable used by a workflow.</summary>
/// <param name="Name">The variable name.</param>
/// <param name="Scope">The run or session scope.</param>
/// <param name="Schema">The variable schema.</param>
/// <param name="InitialValue">The initial value, when supplied.</param>
/// <param name="Description">The variable description, when supplied.</param>
/// <param name="DisplayName">The label shown to workflow authors, when supplied.</param>
public sealed record WorkflowVariable(
    string Name,
    string Scope,
    JsonElement Schema,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingDefault)] JsonElement InitialValue = default,
    string? Description = null,
    string? DisplayName = null)
{
    /// <summary>Gets the key.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Key => (Scope == "session" ? "vars.session." : "vars.") + Name;
}

/// <summary>Describes the typed variables declared by a workflow.</summary>
/// <param name="Version">The workflow data format version.</param>
/// <param name="Variables">The variable declarations.</param>
public sealed record WorkflowData(int Version, WorkflowVariable[] Variables)
{
    internal WorkflowData Pin(IReadOnlyDictionary<string, JsonElement> definitions)
    {
        if (Version != 2 || Variables == null || Variables.Length > 32)
            throw new InvalidDataException(
                "Expected workflow data version 2 and at most 32 variables.");
        HashSet<string> names = [];
        WorkflowVariable[] variables = Variables.Select(
            v =>
        {
            if (v == null || !WorkflowDesign.Identifier(v.Name)
                || !names.Add(v.Name) || !ValidVariable(v))
                throw new InvalidDataException("Invalid or duplicate variable declaration.");
            var schema = ValueSchema.Compile(v.Schema, definitions);
            if (v.InitialValue.ValueKind != JsonValueKind.Undefined)
                schema.Validate(
                v.InitialValue,
                v.Key);
            return v with { Schema = schema.Document };
        }).ToArray();
        return this with { Variables = variables };
    }

    private static bool ValidVariable(WorkflowVariable variable) =>
        variable.Name != "session" && variable.Scope is "run" or "session";
}

/// <summary>Describes how a workflow obtains or constructs a typed value.</summary>
/// <param name="Kind">The binding kind.</param>
/// <param name="Value">The literal value or template, when used.</param>
/// <param name="Source">The referenced source, when used.</param>
/// <param name="Properties">The object property bindings, when used.</param>
/// <param name="From">The conversion input binding, when used.</param>
/// <param name="To">The conversion target type, when used.</param>
/// <param name="Rounding">The integer conversion rounding mode, when used.</param>
/// <param name="Property">The referenced property name, when used.</param>
/// <param name="Fallback">The alternate binding used when the property is unavailable.</param>
/// <param name="Items">The array item bindings, when used.</param>
public sealed record ValueBinding(
    string Kind,
    [property: JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingDefault)] JsonElement Value = default,
    string? Source = null,
    Dictionary<string, ValueBinding>? Properties = null,
    ValueBinding? From = null,
    string? To = null,
    string? Rounding = null,
    string? Property = null,
    ValueBinding? Fallback = null,
    ValueBinding[]? Items = null)
{
    private static JsonElement Schema(string type) => JsonSerializer.SerializeToElement(
        new { type });
    internal IEnumerable<string> Sources()
    {
        if (Source != null)
            yield return Source;
        foreach (ValueBinding child in Children())
            foreach (string key in child.Sources())
                yield return key;
        if (Kind == "template" && Value.ValueKind == JsonValueKind.String)
            foreach (System.Text.RegularExpressions.Match match in WorkflowDesign.Binding.Matches(
                Value.GetString()!))
                yield return match.Value[2..^2];
    }

    private IEnumerable<ValueBinding> Children()
    {
        foreach (ValueBinding child in Properties?.Values ?? Enumerable.Empty<ValueBinding>())
            if (child != null)
                yield return child;
        foreach (ValueBinding child in Items ?? [])
            if (child != null)
                yield return child;
        if (Fallback != null)
            yield return Fallback;
        if (From != null)
            yield return From;
    }

    private bool PropertyAccess =>
        Kind is "has" or "require" or "coalesce" or "safe" || Kind == "optional";

    private bool ValidFields()
    {
        if (PropertyAccess != (Property != null) || (Kind == "coalesce") != (Fallback != null)
            || (Kind == "reference" || PropertyAccess) != (Source != null))
            return false;
        if ((Kind is "literal" or "template") != (Value.ValueKind != JsonValueKind.Undefined)
            || (Kind == "object") != (Properties != null) || (Kind == "array") != (Items != null))
            return false;
        return (Kind == "convert") == (From != null) && (Kind == "convert") == (To != null)
            && ValidRounding();
    }

    private bool ValidRounding() =>
        Rounding == null || To == "integer" && Rounding is
            "exact" or "floor" or "ceiling" or "truncate";

    internal void Check(
        ValueSchema target,
        Func<string, ValueSchema> source,
        string path,
        bool allowAbsent = false)
    {
        if (!ValidFields())
            throw new InvalidDataException($"{path} · Invalid binding fields.");
        bool compatible = Kind switch
        {
            _ when PropertyAccess => CheckProperty(target, source, path, allowAbsent),
            "literal" => CheckLiteral(target, path),
            "reference" => source(Source!).AssignableTo(target),
            "template" when Value.ValueKind == JsonValueKind.String =>
                CheckTemplate(target, source),
            "convert" => CheckConversion(target, source, path),
            "array" when target.Type == "array" => CheckArray(target, source, path),
            "object" when target.Type is "object" or "context" => CheckObject(target, source, path),
            _ => false
        };
        if (!compatible)
            throw new InvalidDataException(
                $"{path} · {Kind} binding is incompatible with {target.Type}.");
    }

    private bool CheckLiteral(ValueSchema target, string path)
    {
        target.Validate(Value, path);
        return true;
    }

    private bool CheckTemplate(ValueSchema target, Func<string, ValueSchema> source)
    {
        foreach (string key in Sources())
            source(key);
        return target.Type == "string";
    }

    private bool CheckProperty(
        ValueSchema target,
        Func<string, ValueSchema> source,
        string path,
        bool allowAbsent)
    {
        ValueSchema fieldSchema = source(Source!).Property(Property!, false)
            ?? throw ValueSchema.Error(path, "Unknown property.");
        if (Kind == "optional")
            return allowAbsent && fieldSchema.AssignableTo(target);
        if (Kind == "has")
            return PrimitiveInput("boolean").AssignableTo(target);
        if (Kind == "coalesce")
            Fallback!.Check(target, source, path + ".fallback");
        return (Kind != "safe" || target.AcceptsNull()) && fieldSchema.NonNullAssignableTo(target);
    }

    private bool CheckConversion(
        ValueSchema target,
        Func<string, ValueSchema> source,
        string path)
    {
        switch (To)
        {
            case "integer" when Rounding != null:
                From!.Check(PrimitiveInput("number"), source, path);
                return target.Type is "integer" or "number";
            case "integer" or "number":
                From!.Check(PrimitiveInput("string"), source, path);
                return To == target.Type || To == "integer" && target.Type == "number";
            case "parse-json":
                From!.Check(PrimitiveInput("string"), source, path);
                return true;
            case "json-text" when target.Type == "string":
                CheckSerializable(source, path);
                return true;
            default:
                return false;
        }
    }

    private void CheckSerializable(Func<string, ValueSchema> source, string path)
    {
        if (From!.Kind == "reference" && From.Source != null)
            From.Check(source(From.Source), source, path);
        else if (From.Kind != "literal" || From.Value.ValueKind == JsonValueKind.Undefined)
            throw new InvalidDataException($"{path} · Select a value to serialise.");
    }

    private bool CheckArray(
        ValueSchema target,
        Func<string, ValueSchema> source,
        string path)
    {
        if (target.Document.TryGetProperty("enum", out _))
            return false;
        int maximum = target.Document.TryGetProperty(
            "maxItems",
            out JsonElement limit) ? limit.GetInt32() : 256;
        if (Items!.Length > maximum)
            throw ValueSchema.Error(
            path,
            "Too many array inputs.");
        var itemSchema = ValueSchema.Compile(target.Document.GetProperty("items"));
        for (int index = 0;
index < Items.Length;
index++)
            (Items[index] ?? throw ValueSchema.Error(
                path,
                "Missing array input.")).Check(
                itemSchema,
                source,
                path + "[" + index + "]",
                allowAbsent: true);
        return true;
    }

    private bool CheckObject(
        ValueSchema target,
        Func<string, ValueSchema> source,
        string path)
    {
        if (target.Document.TryGetProperty("enum", out _))
            return false;
        JsonElement objectContract = target.Type == "context" ? ContextContract.Structure
            : target.Document;
        if (objectContract.TryGetProperty("required", out JsonElement required) &&
            required.EnumerateArray().Any(p => !Properties!.ContainsKey(p.GetString()!)))
            throw new InvalidDataException($"{path} · Missing required object property.");
        foreach ((string? name, ValueBinding? field) in Properties!)
        {
            ValueSchema? property = target.Property(name, false);
            if (property == null || field == null)
                throw new InvalidDataException($"{path} · Undeclared object property.");
            field.Check(
                property,
                source,
                path + "." + name,
                allowAbsent: !objectContract.TryGetProperty(
                "required",
                out JsonElement requiredFields) || !requiredFields.EnumerateArray().Any(p =>
                     p.GetString() == name));
        }
        return true;
    }

    private static ValueSchema PrimitiveInput(string type) => ValueSchema.Compile(Schema(type));

    internal JsonElement Resolve(Func<string, JsonElement> reference) =>
        ResolveOperational(key => new Successful<JsonElement>(reference(key))) switch
        {
            Successful<JsonElement> success => success.Value,
            _ => throw new InvalidOperationException(
                "A successful-only adapter received an operational case.")
        };

    private static OperationalValue<JsonElement> Success(
        JsonElement value) => new Successful<JsonElement>(
        value);

    private static OperationalValue<JsonElement> Combine(
        IEnumerable<KeyValuePair<string, OperationalValue<JsonElement>>> inputs,
        Func<IReadOnlyDictionary<string, JsonElement>, JsonElement> construct)
    {
        // Undefined successful values represent explicit optional omission within a binding.
        BoundInputs resolved = FunctionalInputs.Resolve(
            inputs.Select(
            p => new OperationalInput(
            p.Key,
            false,
            p.Value is Successful<JsonElement> success
                && success.Value.ValueKind == JsonValueKind.Undefined
                ? (OperationalValue<JsonElement>?)null : p.Value)));
        return FunctionalBinding.Map<IReadOnlyDictionary<string, JsonElement>, JsonElement>(
            resolved.Value,
            values => Success(construct(values)));
    }
    internal OperationalValue<JsonElement> ResolveOperational(
        Func<string, OperationalValue<JsonElement>> reference)
    {
        switch (Kind)
        {
            case "literal":
                return Success(Value);
            case "reference":
                return reference(Source!);
            case "object":
                return Combine(
                    Properties!.OrderBy(p => p.Key, StringComparer.Ordinal).Select(
                    p =>
                    new KeyValuePair<string, OperationalValue<JsonElement>>(
                        p.Key,
                        p.Value.ResolveOperational(reference))),
                    values => JsonSerializer.SerializeToElement(values));
            case "array":
                return Combine(
                    Items!.Select(
                    (
                    item,
                    index) => new KeyValuePair<string, OperationalValue<JsonElement>>(
                    index.ToString(
                        "D3",
                        System.Globalization.CultureInfo.InvariantCulture),
                    item.ResolveOperational(reference))),
                    values => JsonSerializer.SerializeToElement(
                        values.OrderBy(
                        p => p.Key,
                        StringComparer.Ordinal).Select(p => p.Value).ToArray()));
            case "template":
                return Combine(
                    Sources().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(
                    key =>
                    new KeyValuePair<string, OperationalValue<JsonElement>>(
                        key,
                        reference(key))),
                    values => RenderTemplate(key => values[key]));
            case "convert":
                return FunctionalBinding.Map<JsonElement, JsonElement>(
                    From!.ResolveOperational(reference),
                    value => Success(
                    To switch
                    {
                        "json-text" => JsonSerializer.SerializeToElement(value.GetRawText()),
                        "parse-json" => ParseText(value),
                        _ => ConvertNumber(value)
                    }));
            case string when PropertyAccess:
                return FunctionalBinding.Map<JsonElement, JsonElement>(
                    reference(Source!),
                    parent =>
                {
                    if (Kind == "coalesce" && !(TryProperty(
                        parent,
                        Property!,
                        out JsonElement field) && field.ValueKind != JsonValueKind.Null))
                        return Fallback!.ResolveOperational(reference);
                    return Success(ReadProperty(_ => parent));
                });
            default:
                throw new InvalidDataException("Unsupported binding.");
        }
    }

    internal static bool TryProperty(JsonElement parent, string property, out JsonElement value)
    {
        value = default;
        if (parent.ValueKind == JsonValueKind.Object)
            return parent.TryGetProperty(
                property,
                out value);
        if (parent.ValueKind != JsonValueKind.Array)
            return false;
        if (!int.TryParse(
            property,
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out int index) || index.ToString(
                System.Globalization.CultureInfo.InvariantCulture) != property || index < 0
                    || index >= parent.GetArrayLength())
            return false;
        value = parent[index];
        return true;
    }

    private JsonElement ReadProperty(Func<string, JsonElement> reference)
    {
        JsonElement parent = reference(Source!);
        JsonElement field = default;
        bool present = TryProperty(parent, Property!, out field);
        if (Kind == "optional")
            return present ? field : default;
        if (Kind == "has")
            return JsonSerializer.SerializeToElement(present);
        if (present && field.ValueKind != JsonValueKind.Null)
            return field;
        if (Kind == "coalesce")
            return Fallback!.Resolve(reference);
        if (Kind == "safe")
            return JsonSerializer.SerializeToElement<object?>(null);
        throw ValueSchema.Error("property", "Required property is missing or null.");
    }

    private JsonElement RenderTemplate(Func<string, JsonElement> reference)
    {
        string template = Value.GetString()!;
        var result = new System.Text.StringBuilder();
        int offset = 0;
        foreach (System.Text.RegularExpressions.Match match in WorkflowDesign.Binding.Matches(
            template))
        {
            JsonElement element = reference(match.Value[2..^2]);
            string value = element.ValueKind == JsonValueKind.String ? element.GetString()!
                : element.GetRawText();
            if (result.Length + match.Index - offset + value.Length > Capacity.MaxValue)
                throw ValueSchema.Error("template", "Expanded text exceeds the input limit.");
            result.Append(template, offset, match.Index - offset).Append(value);
            offset = match.Index + match.Length;
        }
        if (result.Length + template.Length - offset > Capacity.MaxValue)
            throw ValueSchema.Error("template", "Expanded text exceeds the input limit.");
        JsonElement rendered = JsonSerializer.SerializeToElement(
            result.Append(template, offset, template.Length - offset).ToString());
        Capacity.Check("template", Capacity.Size(rendered), Capacity.Current.ValueBytes);
        return rendered;
    }

    private static InvalidDataException ConversionError(string message)
    {
        InvalidDataException error = ValueSchema.Error("conversion", message);
        error.Data["orux.diagnostic"] = "conversion";
        return error;
    }

    private static JsonElement ParseText(JsonElement text)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(text.GetString()!);
        }
        catch (JsonException)
        {
            throw ConversionError("Text is not a valid JSON value.");
        }
    }

    private JsonElement ConvertNumber(JsonElement value)
    {
        if (Rounding != null && ValueSchema.Numeric(value, out decimal numberValue))
        {
            return JsonSerializer.SerializeToElement(
                Rounding switch
                {
                    "floor" => decimal.Floor(numberValue),
                    "ceiling" => decimal.Ceiling(numberValue),
                    "truncate" => decimal.Truncate(numberValue),
                    "exact" when decimal.Truncate(numberValue) == numberValue => numberValue,
                    _ => throw ConversionError("Number cannot be converted exactly to integer.")
                });
        }
        if (value.ValueKind == JsonValueKind.String)
        {
            try
            {
                JsonElement number = JsonSerializer.Deserialize<JsonElement>(value.GetString()!);
                ValueSchema.Compile(Schema(To!)).Validate(number);
                return number;
            }
            catch (Exception e) when (e is InvalidDataException or JsonException)
            {
            }
        }
        throw ConversionError($"Cannot convert text to {To}.");
    }
}

/// <summary>Provides typed workflow operations.</summary>
public sealed class TypedWorkflow(WorkflowDesign graph, Catalog catalog)
{
    internal static ValueSchema Primitive(string type) => ValueSchema.Compile(
        JsonSerializer.SerializeToElement(new { type }));
    /// <summary>Gets the settings.</summary>
    public static readonly IReadOnlyDictionary<string, ValueSchema> Settings =
        new Dictionary<string, ValueSchema>
        {
            ["skills"] = ResourceList(),
            ["tools"] = ResourceList(),
            ["provider"] = Primitive("string"),
            ["model"] = Primitive("string"),
            ["reasoningEffort"] = ValueSchema.Compile(
            JsonSerializer.SerializeToElement(
            new { type = "string", @enum = new[] { "none", "low", "medium", "high" } })),
            ["temperature"] = Range("number", 0, 2),
            ["maxOutputTokens"] = Range("integer", 1, int.MaxValue),
            ["contextBytes"] = Range("integer", 256, ExecutionLimits.MaximumContextBytes)
        };
    private static ValueSchema ResourceList() => ValueSchema.Compile(
        JsonSerializer.SerializeToElement(
        new { type = "array", items = new { type = "string" }, maxItems = 16 }));
    /// <summary>Configures operational outcomes for this row.</summary>
    public WorkflowRow ConfigureOperational(
        WorkflowRow row,
        OperationalLookup values) => Configure(
        row,
        binding => ResolveValue(
        binding,
        values));
    /// <summary>Resolves value.</summary>
    public JsonElement ResolveValue(ValueBinding binding, OperationalLookup values) =>
        ResolveOperational(
            binding,
            values) is Successful<JsonElement> success ? success.Value
                : throw new InvalidOperationException(
            "An unsuccessful value bypassed functional preflight.");
    private WorkflowRow Configure(WorkflowRow row, Func<ValueBinding, JsonElement> resolve)
    {
        static string[] SelectResources(JsonElement value, string[]? permitted)
        {
            string[] selected = value.Deserialize<string[]>()!;
            if (selected.Distinct().Count() != selected.Length || selected.Except(
                permitted ?? []).Any())
                throw new InvalidDataException("resource_selection_denied");
            return selected;
        }
        foreach ((string? key, ValueBinding? binding) in row.InferenceSettings ?? [])
        {
            JsonElement value = resolve(binding);
            Settings[key].Validate(value, key);
            row = key switch
            {
                "skills" => row with { Skills = SelectResources(value, row.Skills) },
                "tools" => row with { Tools = SelectResources(value, row.Tools) },
                "provider" => row with { Provider = value.GetString() },
                "model" => row with { Model = value.GetString()! },
                "reasoningEffort" => row with { ReasoningEffort = value.GetString() },
                "temperature" => row with { Temperature = value.GetSingle() },
                "maxOutputTokens" => row with { MaxOutputTokens = (int)value.GetDecimal() },
                "contextBytes" => row with { ContextBytes = (int)value.GetDecimal() },
                _ => throw new InvalidDataException("invalid_model_settings")
            };
        }
        // Resolve only effective assignments; persist this result once per activity occurrence.
        var trusted = (row.Tools ?? []).Where(
            key => row.ArgumentsFor(key) is { Count: > 0 }).ToDictionary(
            key => key,
            key => row.ArgumentsFor(key)!.ToDictionary(
                p => p.Key,
                p => new ValueBinding(
                "literal",
                resolve(p.Value))));
        return row with { ToolArguments = trusted.Count == 0 ? null : trusted };
    }

    private static ValueSchema Range(string type, int minimum, int maximum) =>
        ValueSchema.Compile(JsonSerializer.SerializeToElement(new { type, minimum, maximum }));
    /// <summary>Defines the failure schema.</summary>
    public static readonly ValueSchema Failure = ValueSchema.Compile(
        JsonSerializer.SerializeToElement(
        new
        {
            type = "object",
            properties = new
            {
                code = new { type = "string" },
                message = new { type = "string" },
                evidence = new
                {
                    type = "object",
                    properties = new
                    {
                        runId = new { type = "string" },
                        visitId = new { type = "string" }
                    },
                    required = new[] { "runId", "visitId" },
                    additionalProperties = false
                }
            },
            required = new[] { "code", "message" },
            additionalProperties = false
        }));

    /// <summary>Builds a key for the port.</summary>
    public static string PortKey(WorkflowRow row, string outcome) => $"ports.{row.Id}.{outcome}";

    /// <summary>Checks whether the row projects callable outcomes.</summary>
    public bool ProjectsCallableOutcomes(WorkflowRow row) =>
        row.Kind == "Intelligent Dispatch" || CallableOutcomes(row) != null;

    private WorkflowOutcome[]? CallableOutcomes(WorkflowRow row)
    {
        if (row.Kind is "Call workflow" or "Loop" && row.Tools is [var key]
            && catalog.TryCallable(key, out CallableWorkflow? target))
            return target.Outcomes;
        return null;
    }
    /// <summary>Checks whether outputs can be evaluated independently.</summary>
    public bool IndependentOutputs(
        WorkflowRow row) => row.Kind is "Choice" or "Race" || ProjectsCallableOutcomes(
        row);

    internal bool OperationalReturn(
        WorkflowRow row) =>
             row.Kind == "Return" && graph.Callable?.Outcomes != null && row.Outcome == null;

    /// <summary>Lists the declared workflow outcomes.</summary>
    public WorkflowOutcome[] DeclaredOutcomes(WorkflowRow row)
    {
        if (OperationalReturn(row))
            return [];
        if (row.Kind == "Race")
        {
            CheckRaceDependencies(
            row,
            []);
            return RaceInputs(row).Select(
                p => new WorkflowOutcome(
                WorkflowOutcome.PortId(
                row.Id,
                p.Row.Id),
                p.Row.Title,
                Output(
                p.Row,
                p.Route.Id).Document)).ToArray();
        }
        if (CallableOutcomes(row) is { } outcomes)
            return outcomes.Where(o => row.Kind != "Loop" || o.Id != row.Loop?.RepeatOutcome)
                .Select(o => o with { Id = WorkflowOutcome.PortId(row.Id, o.Id) })
                .ToArray();
        if (row.Kind == "Intelligent Dispatch")
            return DispatchOutcomes(row);
        return row.Routes.Where(r => r.Id is not ("failed" or "operational")).Select(
            r => new WorkflowOutcome(
            r.Id,
            r.Label,
            Output(
            row,
            r.Id).Document)).ToArray();
    }

    private WorkflowOutcome[] DispatchOutcomes(WorkflowRow row)
    {
        var outcomes = new List<WorkflowOutcome>();
        foreach (string binding in row.Tools ?? [])
        {
            if (!catalog.TryCallable(binding, out CallableWorkflow? callable))
                continue;
            if (row.ToolAssignmentIds?.GetValueOrDefault(
                binding) is not { } assignment || !WorkflowDesign.Identifier(
                assignment))
                throw new InvalidDataException("Assign a stable ID to each configured callable.");
            WorkflowOutcome[] terminal = callable.Outcomes ?? throw new InvalidDataException(
                "Declare callable terminal outcomes.");
            outcomes.AddRange(
                terminal.Select(
                    o => new WorkflowOutcome(
                        WorkflowOutcome.PortId(assignment, o.Id),
                        callable.Name + " \u00b7 " + o.Label,
                        o.Schema)));
        }
        if (outcomes.Select(o => o.Id).Distinct().Count() != outcomes.Count)
            throw new InvalidDataException("Duplicate callable output port.");
        return outcomes.ToArray();
    }

    private void CheckRaceDependencies(WorkflowRow row, HashSet<string> path)
    {
        if (path.Count >= 64 || !path.Add(row.Id))
            throw new InvalidDataException("Cyclic Race contracts.");
        foreach ((WorkflowRow Row, WorkflowRoute Route) input in RaceInputs(row).Where(
            p => p.Row.Kind == "Race"))
            CheckRaceDependencies(
                        input.Row,
                        path);
        path.Remove(row.Id);
    }

    /// <summary>Lists the inputs to the race.</summary>
    public (WorkflowRow Row, WorkflowRoute Route)[] RaceInputs(WorkflowRow race) => graph.Rows
        .SelectMany(
            row => row.Routes.Where(route => route.To == race.Id).Select(route =>
                 (row, route))).ToArray();

    private ValueSchema Response(
        WorkflowRow row) => row.ResponseSchema is { } schema ? ValueSchema.Compile(
        schema) : Primitive("string");

    /// <summary>Adds the supplied value.</summary>
    public static JsonElement Add(JsonElement left, JsonElement right, string type) =>
        WorkflowArithmetic.Add(left, right, type);

    /// <summary>Returns the schema for the return value.</summary>
    public ValueSchema ReturnContract(WorkflowRow row) => ValueSchema.Compile(
        graph.Callable?.Outcomes?.SingleOrDefault(o => o.Id == row.Outcome)?.Schema
        ?? throw new InvalidDataException("Select a declared terminal outcome for Return."));

    /// <summary>Returns the output schema.</summary>
    public ValueSchema Output(WorkflowRow row, string outcome)
    {
        if (outcome == "failed")
            return Failure;
        if (row.Kind == "Race" || ProjectsCallableOutcomes(row))
            return ValueSchema.Compile(
                DeclaredOutcomes(row).SingleOrDefault(o => o.Id == outcome)?.Schema
                ?? throw new InvalidDataException("Unknown callable output port."));
        return row.Kind == "Choice" ? ValueSchema.Compile(
            row.Routes.Single(r => r.Id == outcome).Output?.Schema
            ?? throw new InvalidDataException(
                "Declare a type and literal value for each Choice option.")) : Output(row);
    }

    /// <summary>Returns the declared output contracts.</summary>
    public Dictionary<string, JsonElement> OutputContracts(WorkflowRow row) =>
        DeclaredOutcomes(row).ToDictionary(o => o.Id, o => o.Schema);

    /// <summary>Lists supported operators.</summary>
    public static string[] Operators(ValueSchema left)
    {
        var ops = new List<string>();
        if (left.Type is not ("object" or "array"))
            ops.Add("equals");
        if (!left.Nullable && left.Type is ("integer" or "number"))
            ops.AddRange(["greater", "atLeast"]);
        if (left.Nullable)
            ops.AddRange(["isNull", "isNotNull"]);
        return ops.ToArray();
    }

    /// <summary>Returns the comparison schema.</summary>
    public static ValueSchema Comparison(ValueSchema left)
    {
        string type = left.Type is "integer" or "number" ? "number" : left.Type;
        return left.Nullable && type != "null" ? ValueSchema.Compile(
            JsonSerializer.SerializeToElement(new
            {
                type =
                 new[] { type, "null" }
            })) : Primitive(type);
    }

    /// <summary>Finds the workflow variable.</summary>
    public WorkflowVariable Variable(WorkflowRow row) => graph.Data!.Variables.SingleOrDefault(
        v => v.Name == row.Variable &&
        v.Scope == (row.VariableScope ?? "run"))
            ?? throw new InvalidDataException("Unknown declared variable.");

    /// <summary>Returns the output schema.</summary>
    public ValueSchema Output(WorkflowRow row)
    {
        if (row.Kind == "Race" || ProjectsCallableOutcomes(row))
            throw new InvalidDataException(
            "Select a callable outcome port, not the whole activity.");
        if (catalog.SelectedTool(row) is { } tool)
            return ValueSchema.Compile(tool.OutputSchema);
        if (catalog.Activities.GetValueOrDefault(row.Kind)?.OutputSchema is { } result)
            return ValueSchema.Compile(result);
        return row.Kind switch
        {
            "Workflow Input" => ValueSchema.Compile(
                graph.Callable?.Input.Contract ?? throw new InvalidDataException(
                "Declare the workflow input contract.")),
            "Return" => OperationalReturn(row) ? Primitive("null") : ReturnContract(row),
            "Set variable" => ValueSchema.Compile(Variable(row).Schema),
            "Condition" or "Confirmation" => Primitive("boolean"),
            _ => ActivityOutput(row)
        };
    }

    internal static bool StructuredResult(WorkflowRow row) =>
        row.Kind is "Construct Object" or "Construct Array" or "Convert" or "Fallback";

    private static ValueSchema ActivityOutput(WorkflowRow row) =>
        row.Kind switch
        {
            "Parallel" or "Merge" or "Join" => Primitive("null"),
            "Cancel" or "Wait for settlement" => Primitive("null"),
            _ when StructuredResult(row) => ValueSchema.Compile(
                row.ResponseSchema ?? throw new InvalidDataException(
                    "Declare the activity result contract.")),
            "Format text" => Primitive("string"),
            "Text input" or "Managed Inference" or "Managed Agent" =>
                row.ResponseSchema is { } schema
                    ? ValueSchema.Compile(schema) : Primitive("string"),
            "Choice" => throw new InvalidDataException(
                "Select a Choice output port, not the activity as a whole."),
            _ => throw new InvalidDataException("Activity has no typed execution contract.")
        };
    internal (string Key, ValueSchema Schema, string[] Path) Source(string source)
    {
        string[] parts = source.Split('.');
        if (source == "error" || source.StartsWith(
            "error.",
            StringComparison.Ordinal))
            return ("error", Failure, parts[1..]);
        if (parts[0] == "ports")
            return PortSource(parts);
        if (parts[0] == "failure" && parts.Length >= 2 && graph.Rows.Any(
            r => r.Id == parts[1] && r.Routes.Any(e => e.Id == "failed")))
            return ("failure." + parts[1], Failure, parts[2..]);
        if (parts[0] == "input" && graph.Callable != null)
            return ("input", ValueSchema.Compile(
                JsonSerializer.SerializeToElement(graph.Callable.Input.Schema())), parts[1..]);
        if (parts[0] == "vars")
            return VariableSource(parts);
        WorkflowRow row = graph.Rows.SingleOrDefault(
            r => r.Id == parts[0]) ?? throw new InvalidDataException("Unknown activity binding.");
        return (row.Id, Output(row), parts[1..]);
    }

    private (string, ValueSchema, string[]) PortSource(string[] parts)
    {
        if (parts.Length < 3)
            throw new InvalidDataException("Select an activity and output port.");
        WorkflowRow? owner = graph.Rows.SingleOrDefault(r => r.Id == parts[1]);
        if (parts[2] == "operational" || owner == null || !owner.Routes.Any(r => r.Id == parts[2]))
            throw new InvalidDataException("Unknown output port.");
        return (PortKey(owner, parts[2]), Output(owner, parts[2]), parts[3..]);
    }

    private (string, ValueSchema, string[]) VariableSource(string[] parts)
    {
        bool session = parts.ElementAtOrDefault(1) == "session";
        int count = session ? 3 : 2;
        WorkflowVariable variable = graph.Data!.Variables.SingleOrDefault(
            v => v.Name == parts.ElementAtOrDefault(count - 1) &&
            v.Scope == (session ? "session" : "run"))
                ?? throw new InvalidDataException("Unknown variable binding.");
        return (variable.Key, ValueSchema.Compile(variable.Schema), parts[count..]);
    }

    /// <summary>Returns the source schema.</summary>
    public ValueSchema SourceSchema(string source)
    {
        (string _, ValueSchema? schema, string[]? path) = Source(source);
        foreach (string part in path)
            schema = schema.Property(
                        part) ?? throw new InvalidDataException(
                        $"Property {source} is missing or optional.");
        return schema;
    }

    // Inspect only operational sources. Missing paths and successful expressions are not
    // evaluated: an operational continuation can legitimately bypass their producers.
    // Coalesce still inspects its fallback only when the present parent selects it.
    internal IEnumerable<UnsuccessfulInput> OperationalSources(
        ValueBinding binding,
        IReadOnlyDictionary<string, OperationalValue<JsonElement>> values) => OperationalSources(
            binding,
            key => values.TryGetValue(
            key,
            out OperationalValue<JsonElement> value) ? value : (OperationalValue<JsonElement>
                ?)null);

    /// <summary>Lists sources of unsuccessful inputs.</summary>
    public IEnumerable<UnsuccessfulInput> OperationalSources(
        ValueBinding binding,
        OperationalLookup values)
        => new OperationalSourcesReader(this, values).Read(binding);
    internal OperationalValue<JsonElement> ResolveOperational(
        ValueBinding binding,
        IReadOnlyDictionary<string, OperationalValue<JsonElement>> values,
        Action<string, OperationalValue<JsonElement>>? observe = null) => ResolveOperational(
            binding,
            key => values.TryGetValue(
            key,
            out OperationalValue<JsonElement> value) ? value : (OperationalValue<JsonElement>?)null,
            observe);

    /// <summary>Resolves operational.</summary>
    public OperationalValue<JsonElement> ResolveOperational(
        ValueBinding binding,
        OperationalLookup values,
        Action<string, OperationalValue<JsonElement>>? observe = null) =>
             binding.ResolveOperational(
            source =>
    {
        (string? key, ValueSchema? schema, string[]? path) = Source(source);
        if (values(key) is not { } value)
            throw new InvalidDataException($"Uninitialised {key}.");
        if (value is OperationalFailure or OperationalCancelled)
            observe?.Invoke(source, value);
        return FunctionalBinding.Map<JsonElement, JsonElement>(
            value,
            success =>
        {
            schema.Validate(success, key);
            foreach (string part in path)
                success = success.GetProperty(part);
            return new Successful<JsonElement>(success);
        });
    });

    internal void Check(
        WorkflowRow row,
        HashSet<string> available,
        HashSet<string>? unconditional = null)
        => new WorkflowBindingValidation(
            this,
            graph,
            catalog,
            row,
            available,
            unconditional).Check();
    /// <summary>Selects the routes for an outcome.</summary>
    public static HashSet<string> OnOutcome(
        WorkflowRow row,
        string outcome,
        HashSet<string> before)
    {
        var next = before.ToHashSet();
        if (outcome == "operational")
        {
            next.Add("$operational");
            return next;
        }
        if (row.RecoveryInput != null)
            next.Remove("$operational");
        foreach (WorkflowRoute route in row.Routes)
            next.Remove(PortKey(row, route.Id));
        next.Add(PortKey(row, outcome));
        string failure = "failure." + row.Id;
        if (outcome == "failed")
        {
            next.Remove(row.Id);
            next.Add(failure);
        }
        else
        {
            next.Remove(failure);
            if (row.Kind is not ("Choice" or "Race") && !(row.Kind == "Intelligent Dispatch"))
                next.Add(row.Id);
            else
                next.Remove(row.Id);
            if (row.Kind == "Set variable")
                next.Add(row.VariableKey());
        }
        return next;
    }

    /// <summary>Finds the input schema.</summary>
    public ValueSchema? Input(WorkflowRow row)
    {
        if (OperationalReturn(row))
            return null;
        if (catalog.SelectedTool(row) is { } tool)
            return ValueSchema.Compile(tool.InputSchema);
        if (row.SingleCallable
            && row.Tools is [var key] && catalog.TryCallable(
            key,
            out CallableWorkflow? target))
            return ValueSchema.Compile(JsonSerializer.SerializeToElement(target.Input.Schema()));
        if (row.Kind == "Load Skill" && row.FileSource != null)
            return Primitive("string");
        if (row.Kind == "Create Context" && ComposedContext(row.Value))
            return ValueSchema.Compile(ContextContract.ContextInput);
        return ActivityInput(row);
    }

    private bool ComposedContext(ValueBinding? binding) => binding switch
    {
        { Kind: "object" } => true,
        { Kind: "literal", Value.ValueKind: JsonValueKind.Object } => true,
        { Kind: "reference", Source: { Length: > 0 } source } =>
            SourceSchema(source).Type == "object",
        _ => false,
    };

    private ValueSchema? ActivityInput(WorkflowRow row)
    {
        return row.Kind switch
        {
            _ when catalog.Activities.GetValueOrDefault(
                row.Kind)?.InputSchema is { } input => ValueSchema.Compile(
                input),
            "Set variable" when row.Op == "add" => Primitive(Output(row).Type),
            "Set variable" or "Return" or "Format text" => Output(row),
            _ when StructuredResult(row) => Output(row),
            _ when row.IsCustomAi => ValueSchema.Compile(ContextContract.Schema),
            _ when row.IsAi || WorkflowDesign.Human(row.Kind) => Primitive("string"),
            _ => null
        };
    }
}

internal sealed class OperationalSourcesReader(TypedWorkflow workflow, OperationalLookup values)
{
    private OperationalValue<JsonElement>? Lookup(string source)
    {
        (string? key, ValueSchema _, string[]? path) = workflow.Source(source);
        if (values(key) is not { } value)
            return null;
        if (value is not Successful<JsonElement> success)
            return value;
        JsonElement current = success.Value;
        foreach (string part in path)
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(
                part,
                out current))
                return null;
        return new Successful<JsonElement>(current);
    }

    internal IEnumerable<UnsuccessfulInput> Read(ValueBinding binding)
    {
        if (binding.Kind == "literal")
            yield break;
        if (binding.Kind == "convert")
        {
            foreach (UnsuccessfulInput item in Read(binding.From!))
                yield return item;
            yield break;
        }
        if (binding.Kind is "object" or "array")
        {
            foreach (UnsuccessfulInput item in Children(binding))
                yield return item;
            yield break;
        }
        if (binding.Kind == "template")
        {
            foreach (UnsuccessfulInput item in Template(binding))
                yield return item;
            yield break;
        }
        foreach (UnsuccessfulInput item in Reference(binding))
            yield return item;
    }

    private IEnumerable<UnsuccessfulInput> Reference(ValueBinding binding)
    {
        OperationalValue<JsonElement>? parent = Lookup(binding.Source!);
        if (parent is { } operation && operation is OperationalFailure or OperationalCancelled)
            yield return new(binding.Source!, operation);
        else if (binding.Kind == "coalesce" && parent is { } present
            && present is Successful<JsonElement> success && NeedsFallback(binding, success.Value))
            foreach (UnsuccessfulInput item in Read(binding.Fallback!))
                yield return item;
    }

    private static bool NeedsFallback(ValueBinding binding, JsonElement value) =>
        !ValueBinding.TryProperty(value, binding.Property!, out JsonElement field)
        || field.ValueKind == JsonValueKind.Null;

    private IEnumerable<UnsuccessfulInput> Children(ValueBinding binding)
    {
        static string Index(int index) =>
            index.ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
        IEnumerable<KeyValuePair<string, ValueBinding>> children = binding.Kind == "object"
            ? binding.Properties!.OrderBy(p => p.Key, StringComparer.Ordinal)
                .Select(
                    (property, index) => KeyValuePair.Create(
                        Index(index) + "." + property.Key,
                        property.Value))
            : binding.Items!.Select((child, index) => KeyValuePair.Create(Index(index), child));
        foreach ((string id, ValueBinding child) in children)
            foreach (UnsuccessfulInput item in Read(child))
                yield return item with { Id = id + ":" + item.Id };
    }

    private IEnumerable<UnsuccessfulInput> Template(ValueBinding binding)
    {
        foreach (string source in binding.Sources().Distinct(StringComparer.Ordinal))
            if (Lookup(source) is { } value && value is OperationalFailure or OperationalCancelled)
                yield return new(source, value);
    }
}

internal static class WorkflowArithmetic
{
    internal static JsonElement Add(JsonElement left, JsonElement right, string type)
    {
        TypedWorkflow.Primitive(type).Validate(right, "operand");
        decimal a = left.GetDecimal();
        decimal b = right.GetDecimal();
        decimal sum = a + b;
        if (Units(a) + Units(b) != Units(sum))
            throw new InvalidDataException("Addition exceeds the supported decimal precision.");
        return JsonSerializer.SerializeToElement(sum);
    }

    private static BigInteger Units(decimal value)
    {
        Span<int> bits = stackalloc int[4];
        decimal.GetBits(value, bits);
        BigInteger mantissa = ((BigInteger)(uint)bits[2] << 64)
            | ((BigInteger)(uint)bits[1] << 32) | (uint)bits[0];
        BigInteger units = mantissa * BigInteger.Pow(
            10,
            28 - ((bits[3] >> 16) & 255));
        return bits[3] < 0 ? -units : units;
    }
}
