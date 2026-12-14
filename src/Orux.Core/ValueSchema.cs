using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orux.Core;

/// <summary>A bounded schema resolved against explicitly supplied definitions.</summary>
public sealed class ValueSchema
{
    /// <summary>Limits the declared capacity of an array.</summary>
    public const int MaximumArrayItems = 1024;

    /// <summary>The largest integer supported by the schema.</summary>
    public const long MaximumInteger = 9007199254740991;
    /// <summary>Gets the resolved schema document.</summary>
    public JsonElement Document { get; }
    /// <summary>Gets the schema value type.</summary>
    public string Type { get; }
    /// <summary>Gets whether the schema permits a null value.</summary>
    public bool Nullable { get; }
    /// <summary>Creates a schema document suitable for a model provider.</summary>
    public JsonElement ProviderSchema()
    {
        JsonObject node = JsonNode.Parse(
            Type == "context" ? ContextContract.Structure.GetRawText() : Document.GetRawText()
        )!.AsObject();
        if (Type == "context" && Nullable)
            node["type"] = new JsonArray("object", "null");
        if (node["properties"] is JsonObject fields)
            foreach ((string name, ValueSchema child) in properties) fields[name] = JsonNode.Parse(
                child.ProviderSchema().GetRawText()
            );
        if (items != null)
            node["items"] = JsonNode.Parse(items.ProviderSchema().GetRawText());
        return JsonSerializer.SerializeToElement(node);
    }
    /// <summary>Gets whether the schema includes a context value.</summary>
    public bool ContainsContext =>
        Type == "context"
        || properties.Values.Any(p => p.ContainsContext)
        || items?.ContainsContext == true;

    private readonly Dictionary<string, ValueSchema> properties = new(StringComparer.Ordinal);
    private readonly HashSet<string> required = new(StringComparer.Ordinal);
    private readonly ValueSchema? items;
    private readonly bool additional;
    private readonly JsonElement[]? choices;
    private readonly decimal minimum, maximum;
    private readonly int maxLength, maxItems;

    internal static InvalidDataException Error(string path, string message) =>
        new($"{path} · {message}") { Data = { ["orux.value"] = true } };

    private static readonly Dictionary<string, ValueSchema> cache = new(StringComparer.Ordinal);
    private static readonly Queue<string> insertionOrder = new();

    /// <summary>Compiles a bounded schema using the supplied definitions.</summary>
    public static ValueSchema Compile(
        JsonElement document,
        IReadOnlyDictionary<string, JsonElement>? definitions = null
    )
    {
        int nodes = 0, bytes = 0;
        if (document.ValueKind != JsonValueKind.Object)
            throw Error("$", "Expected schema object.");
        string? key = definitions == null ? document.GetRawText() : null;
        if (key == null || key.Length > 8192)
            return new(
                document,
                definitions,
                "$",
                0,
                ref nodes,
                ref bytes,
                []
            );
        lock (cache)
            if (cache.TryGetValue(key, out ValueSchema? prior))
                return prior;
        var compiled = new ValueSchema(document, null, "$", 0, ref nodes, ref bytes, []);
        lock (cache)
        {
            if (cache.TryAdd(key, compiled))
            {
                insertionOrder.Enqueue(key);
                if (insertionOrder.Count > 128)
                    cache.Remove(insertionOrder.Dequeue());
            }
        }
        return compiled;
    }

    private ValueSchema(
        JsonElement schema,
        IReadOnlyDictionary<string, JsonElement>? definitions,
        string path,
        int depth,
        ref int nodes,
        ref int bytes,
        HashSet<string> resolving
    )
    {
        List<string> followed = [];
        schema = Resolve(
            schema,
            definitions,
            path,
            ref depth,
            ref nodes,
            ref bytes,
            resolving,
            followed
        );
        string[] kinds = ReadKinds(schema, path);
        Type = kinds.FirstOrDefault(t => t != "null") ?? "null";
        Nullable = kinds.Contains("null");
        CheckKeywords(schema, path);
        JsonObject projected = JsonNode.Parse(schema.GetRawText())!.AsObject();
        if (Type == "context")
            LoadContext();
        minimum = Bound(schema, path, "minimum", -MaximumInteger);
        maximum = Bound(schema, path, "maximum", MaximumInteger);
        maxLength = Limit(schema, path, "maxLength", Capacity.MaxContext);
        maxItems = schema.TryGetProperty("maxItems", out _)
            ? Limit(schema, path, "maxItems", MaximumArrayItems)
            : 256;
        if (minimum > maximum)
            throw Error(path, "Inverted numeric range.");
        additional = AllowAdditional(schema, path);
        LoadProperties(
            schema,
            projected,
            definitions,
            path,
            depth,
            ref nodes,
            ref bytes,
            resolving
        );
        if (Type == "array")
        {
            if (!schema.TryGetProperty("items", out JsonElement element))
                throw Error(path, "Missing array item type.");
            items = new(
                element,
                definitions,
                path + "[]",
                depth + 1,
                ref nodes,
                ref bytes,
                resolving
            );
            projected["items"] = JsonNode.Parse(items.Document.GetRawText());
        }
        choices = ReadChoices(schema, path);
        Document = JsonSerializer.SerializeToElement(projected);
        foreach (string key in followed) resolving.Remove(key);
    }

    private static JsonElement Resolve(
        JsonElement schema,
        IReadOnlyDictionary<string, JsonElement>? definitions,
        string path,
        ref int depth,
        ref int nodes,
        ref int bytes,
        HashSet<string> resolving,
        List<string> followed
    )
    {
        while (true)
        {
            if (depth > 12 || ++nodes > 256 || schema.ValueKind != JsonValueKind.Object)
                throw Error(path, "Expected a bounded schema object.");
            bytes += Encoding.UTF8.GetByteCount(schema.GetRawText());
            if (bytes > 131072)
                throw Error(path, "Schema size limit exceeded.");
            if (!schema.TryGetProperty("$ref", out JsonElement reference))
                break;
            string key = reference.ValueKind == JsonValueKind.String ? reference.GetString()! : "";
            if (!ValidReference(schema, key) || definitions == null
                    || !definitions.TryGetValue(key, out schema) || !resolving.Add(key))
                throw Error(path, "Unresolved, recursive or invalid type reference.");
            followed.Add(key);
            depth++;
        }
        return schema;
    }

    private static bool ValidReference(JsonElement schema, string key) =>
        schema.EnumerateObject().Count() == 1
        && (key.StartsWith("local:", StringComparison.Ordinal)
            || key.StartsWith("global:", StringComparison.Ordinal));

    private static string[] ReadKinds(JsonElement schema, string path)
    {
        if (!schema.TryGetProperty("type", out JsonElement type))
            throw Error(path, "Missing type.");
        string[] kinds;
        if (type.ValueKind == JsonValueKind.String)
            kinds = [type.GetString()!];
        else if (type.ValueKind == JsonValueKind.Array)
            kinds = type.EnumerateArray().Select(
                x => x.ValueKind == JsonValueKind.String ? x.GetString()! : ""
            ).ToArray();
        else
            kinds = [];
        if (kinds.Length is < 1 or > 2 || kinds.Distinct().Count() != kinds.Length ||
            (kinds.Length == 2 && !kinds.Contains("null")))
            throw Error(path, "Unsupported type union.");
        return kinds;
    }

    private void CheckKeywords(JsonElement schema, string path)
    {
        string[] specific = Type switch
        {
            "object" => ["properties", "required", "additionalProperties"],
            "array" => ["items", "maxItems"],
            "integer" or "number" => ["minimum", "maximum"],
            "string" => ["maxLength"],
            "boolean" or "null" or "context" => [],
            _ => throw Error(path, "Unsupported type.")
        };
        CheckFields(schema, path, specific);
    }

    private static void CheckFields(JsonElement schema, string path, string[] specific)
    {
        HashSet<string> seen = [];
        foreach (JsonProperty field in schema.EnumerateObject())
            if (!seen.Add(
                field.Name
            ) || (field.Name is not ("type" or "enum" or "description") && !specific.Contains(
                field.Name
            )))
                throw Error(path, "Unsupported or duplicate schema keyword.");
        if (schema.TryGetProperty(
            "description",
            out JsonElement description
        ) && description.ValueKind != JsonValueKind.String)
            throw Error(path, "Expected a text description.");
    }

    private void LoadContext()
    {
        ValueSchema structure = Compile(ContextContract.Structure);
        foreach (KeyValuePair<string, ValueSchema> property in structure.properties)
            properties.Add(property.Key, property.Value);
        required.UnionWith(structure.required);
    }

    private static decimal Bound(
        JsonElement schema,
        string path,
        string name,
        decimal fallback
    )
    {
        if (!schema.TryGetProperty(name, out JsonElement value))
            return fallback;
        return Numeric(value, out decimal n) ? n : throw Error(path, $"Invalid {name}.");
    }

    private static int Limit(JsonElement schema, string path, string key, int cap)
    {
        decimal limit = Bound(schema, path, key, cap);
        return limit >= 0 && limit <= cap && decimal.Truncate(limit) == limit
            ? (int)limit : throw Error(path, $"Invalid {key}.");
    }

    private static bool AllowAdditional(JsonElement schema, string path)
    {
        if (!schema.TryGetProperty("additionalProperties", out JsonElement value))
            return true;
        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw Error(path, "Expected boolean additionalProperties.");
        return value.GetBoolean();
    }

    private void LoadProperties(
        JsonElement schema,
        JsonObject projected,
        IReadOnlyDictionary<string, JsonElement>? definitions,
        string path,
        int depth,
        ref int nodes,
        ref int bytes,
        HashSet<string> resolving
    )
    {
        if (schema.TryGetProperty("properties", out JsonElement props))
        {
            if (props.ValueKind != JsonValueKind.Object)
                throw Error(path, "Expected properties object.");
            var fields = new JsonObject();
            foreach (JsonProperty p in props.EnumerateObject())
            {
                if (!WorkflowDesign.Identifier(p.Name) || properties.ContainsKey(p.Name)
                    || properties.Count >= 64)
                    throw Error(path, "Invalid or duplicate property.");
                var child = new ValueSchema(
                    p.Value,
                    definitions,
                    path + "." + p.Name,
                    depth + 1,
                    ref nodes,
                    ref bytes,
                    resolving
                );
                properties.Add(p.Name, child);
                fields[p.Name] = JsonNode.Parse(child.Document.GetRawText());
            }
            projected["properties"] = fields;
        }
        if (schema.TryGetProperty("required", out JsonElement req))
        {
            if (req.ValueKind != JsonValueKind.Array || req.EnumerateArray().Any(
                x => x.ValueKind != JsonValueKind.String ||
                !properties.ContainsKey(x.GetString()!) || !required.Add(x.GetString()!)
            ))
                throw Error(path, "Invalid required property.");
        }
    }

    private JsonElement[]? ReadChoices(JsonElement schema, string path)
    {
        if (Type == "context" && schema.TryGetProperty("enum", out _))
            throw Error(path, "Context enumeration is unsupported.");
        if (schema.TryGetProperty("enum", out JsonElement values))
        {
            if (values.ValueKind != JsonValueKind.Array || values.GetArrayLength() is < 1 or > 64)
                throw Error(path, "Invalid enum.");
            JsonElement[] entries = values.EnumerateArray().Select(x => x.Clone()).ToArray();
            for (int i = 0; i < entries.Length; i++)
            {
                Validate(entries[i], path);
                if (entries.Take(i).Any(
                    x => JsonElement.DeepEquals(
                    x,
                    entries[i]
                )
                ))
                    throw Error(path, "Duplicate enum value.");
            }
            return entries;
        }
        return null;
    }

    internal static bool Numeric(JsonElement value, out decimal result)
    {
        result = 0;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out result))
            return false;
        if (result is < -MaximumInteger or > MaximumInteger)
            return false;
        return JsonElement.DeepEquals(value, JsonSerializer.SerializeToElement(result)) &&
            decimal.TryParse(
                ((double)result).ToString("R", CultureInfo.InvariantCulture),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out decimal roundTrip
            ) && roundTrip == result;
    }

    /// <summary>Returns the schema for a property or indexed item when available.</summary>
    public ValueSchema? Property(string name, bool guaranteed = true)
    {
        if (Type == "array" && !guaranteed && ValidIndex(name))
            return items;
        return !guaranteed || (!Nullable && required.Contains(name))
            ? properties.GetValueOrDefault(name)
            : null;
    }

    private bool ValidIndex(string name) =>
        int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out int index)
        && index.ToString(CultureInfo.InvariantCulture) == name && index >= 0 && index < maxItems;

    /// <summary>Validates a value against the schema.</summary>
    public void Validate(JsonElement value, string path = "$", Capacity? policy = null)
    {
        if (value.ValueKind == JsonValueKind.Undefined)
            throw Error(path, "Missing value.");
        policy ??= Capacity.Safety;
        int bytes = Type == "context" ? 0 : Capacity.Size(value);
        Capacity.Check(
            ContainsContext ? "envelope" : "value",
            bytes,
            ContainsContext ? policy.EnvelopeBytes : policy.ValueBytes
        );
        // A missing, null or tiny Context cannot subsidise unrelated data.
        // Previously admitted envelopes still restore under the safety policy.
        bool partition = bytes > policy.ValueBytes && !ReferenceEquals(policy, Capacity.Safety);
        int contextBytes = ValidateNode(value, path, policy, partition);
        if (partition)
            Capacity.Check("ordinary envelope data", bytes - contextBytes, policy.ValueBytes);
    }

    internal void ValidateStructure(JsonElement value) => ValidateNode(value, "$context");

    private int ValidateNode(
        JsonElement value,
        string path,
        Capacity? policy = null,
        bool partition = false
    )
    {
        if (Type == "context" && value.ValueKind != JsonValueKind.Null)
            return ContextContract.ValidateAndMeasure(value, true, policy);

        int contextBytes = 0;
        bool valid = value.ValueKind == JsonValueKind.Null ? Nullable : MatchesType(value);
        if (!valid || choices != null && !choices.Any(c => JsonElement.DeepEquals(c, value)))
            throw Error(
                path,
                $"Expected {Type} within its declared constraints, received {value.ValueKind}."
            );
        if (value.ValueKind == JsonValueKind.Object)
            contextBytes += ValidateObject(value, path, policy, partition);
        if (value.ValueKind == JsonValueKind.Array)
            foreach (JsonElement item in value.EnumerateArray())
                contextBytes += items!.ValidateNode(item, path + "[]", policy, partition);
        if (partition && value.ValueKind == JsonValueKind.Object)
            contextBytes += ProjectionSize(value, policy!);
        return contextBytes;
    }

    private int ProjectionSize(JsonElement value, Capacity policy)
    {
        int contextBytes = 0;
        if (properties.TryGetValue("messages", out ValueSchema? schema)
            && value.TryGetProperty("messages", out JsonElement messages)
            && JsonElement.DeepEquals(
                schema.Document,
                ContextContract.Structure.GetProperty("properties").GetProperty("messages")
            )
        )
        {
            // Append and response projections use the portable message array.
            int size = Capacity.Size(messages);
            Capacity.Check("message projection", size, policy!.ContextBytes);
            contextBytes += size;
            if (
                properties.ContainsKey("text")
                && value.TryGetProperty("text", out JsonElement text)
                && text.ValueKind == JsonValueKind.String
                && IsTextProjection(messages, text.GetString()!)
            )
                contextBytes += Capacity.Size(text);
        }
        return contextBytes;
    }

    private static bool IsTextProjection(JsonElement messages, ReadOnlySpan<char> remaining)
    {
        foreach (JsonElement message in messages.EnumerateArray())
            foreach (JsonElement part in message.GetProperty("content").EnumerateArray())
                if (
                    part.GetProperty("kind").ValueEquals("text")
                    && part.TryGetProperty("text", out JsonElement content)
                )
                {
                    ReadOnlySpan<char> segment = content.GetString().AsSpan();
                    if (!remaining.StartsWith(segment, StringComparison.Ordinal))
                        return false;
                    remaining = remaining[segment.Length..];
                }
        return remaining.IsEmpty;
    }

    private bool MatchesType(JsonElement value) =>
        Type switch
        {
            "integer" or "number" => MatchesNumber(value),
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "string" => value.ValueKind == JsonValueKind.String
                && value.GetString()!.EnumerateRunes().Count() <= maxLength,
            "array" => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() <= maxItems,
            "object" => value.ValueKind == JsonValueKind.Object,
            _ => false
        };

    private bool MatchesNumber(JsonElement value)
    {
        if (!Numeric(value, out decimal n) || n < minimum || n > maximum)
            return false;
        return Type == "number" || decimal.Truncate(n) == n;
    }

    private int ValidateObject(JsonElement value, string path, Capacity? policy, bool partition)
    {
        int contextBytes = 0;
        HashSet<string> seen = [];
        foreach (JsonProperty field in value.EnumerateObject())
        {
            if (!seen.Add(field.Name) || seen.Count > 64)
                throw Error(path, "Duplicate or excess property.");
            if (properties.TryGetValue(field.Name, out ValueSchema? child))
                contextBytes += child.ValidateNode(
                    field.Value,
                    path + "." + field.Name,
                    policy,
                    partition
                );
            else if (!additional)
                throw Error(path, "Unexpected property.");
            else
                ValidateExtra(field.Value, path, 1);
        }
        foreach (string name in required)
            if (!seen.Contains(name))
                throw Error(path + "." + name, "Missing required property.");
        return contextBytes;
    }

    internal static void ValidateLogicalJson(JsonElement value) => ValidateExtra(value, "$", 0);

    private static void ValidateExtra(JsonElement value, string path, int depth)
    {
        if (depth > 12 || ExceedsLimits(value))
            throw Error(path, "Additional property exceeds value limits.");
        if (value.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> names = [];
            foreach (JsonProperty field in value.EnumerateObject())
            {
                if (!names.Add(field.Name) || names.Count > 64)
                    throw Error(path, "Duplicate or excess property.");
                ValidateExtra(field.Value, path, depth + 1);
            }
        }
        if (value.ValueKind == JsonValueKind.Array)
            foreach (JsonElement child in value.EnumerateArray()) ValidateExtra(
                child,
                path,
                depth + 1
            );
    }

    private static bool ExceedsLimits(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && !Numeric(value, out _) ||
        value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 256;

    internal bool AcceptsNull() => Nullable && (choices == null || choices.Any(
        c => c.ValueKind == JsonValueKind.Null
    ));
    internal bool NonNullAssignableTo(ValueSchema destination) => AssignableTo(destination, true);
    /// <summary>Checks whether every permitted source value fits the destination schema.</summary>
    public bool AssignableTo(ValueSchema destination) => AssignableTo(destination, false);

    private bool AssignableTo(ValueSchema destination, bool nonNull)
    {
        if (choices != null)
            return ChoicesFit(destination, nonNull);
        if (nonNull && Type == "null")
            return true;
        if (!nonNull && Nullable && !destination.Nullable || destination.choices != null)
            return false;
        if (Type == "null")
            return destination.Nullable;
        if (Type != destination.Type && !(Type == "integer" && destination.Type == "number"))
            return false;
        return BoundsFit(destination) && (Type != "object" || PropertiesFit(destination));
    }

    private bool ChoicesFit(ValueSchema destination, bool nonNull)
    {
        try
        {
            foreach (JsonElement entry in choices!)
                if (!nonNull || entry.ValueKind != JsonValueKind.Null)
                    destination.Validate(entry);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private bool BoundsFit(ValueSchema destination)
    {
        if (minimum < destination.minimum || maximum > destination.maximum ||
            maxLength > destination.maxLength || maxItems > destination.maxItems)
            return false;
        if (items != null && !items.AssignableTo(destination.items!))
            return false;
        return true;
    }

    private bool PropertiesFit(ValueSchema destination)
    {
        if (!destination.required.IsSubsetOf(required) || additional && !destination.additional)
            return false;
        foreach ((string name, ValueSchema target) in destination.properties)
        {
            if (properties.TryGetValue(name, out ValueSchema? source))
            {
                if (!source.AssignableTo(target))
                    return false;
            }
            else if (additional)
                return false;
        }
        return properties.All(
            p => destination.properties.ContainsKey(p.Key) ||
            destination.additional && p.Value.FitsExtra(1)
        );
    }

    private bool FitsExtra(int depth)
    {
        if (depth > 12)
            return false;
        if (Type == "array")
            return maxItems <= 256 && items!.FitsExtra(depth + 1);
        if (Type == "object")
            return !additional && properties.Values.All(p => p.FitsExtra(depth + 1));
        return true;
    }
}
