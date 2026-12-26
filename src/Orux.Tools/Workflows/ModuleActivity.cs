using Orux.Core;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.Workflows;

/// <summary>Marks an activity property as a registered tool reference.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class RegisteredToolReferenceAttribute : Attribute;

/// <summary>Registers a native activity for workflow authoring.</summary>
/// <param name="Type">The native activity type.</param>
/// <param name="GrantType">The required resource grant type, when configured.</param>
/// <param name="GrantId">The required resource grant identifier, when configured.</param>
/// <param name="Projection">The explicit authoring descriptor, when supplied.</param>
public sealed record AuthorableActivity(
    Type Type,
    string? GrantType,
    string? GrantId,
    BlockDescriptor? Projection = null
);

/// <summary>Registers native activities for use in workflow authoring.</summary>
public static class AuthoringExtensions
{
    /// <summary>Registers a module activity and its optional required grant.</summary>
    public static void AddAuthorableActivity<T>(
        this ActivityRegistry module,
        string? grantType = null,
        string? grantId = null
    )
        where T : ModuleActivity
    {
        if ((grantType == null) != (grantId == null))
            throw new ArgumentException(
            "Incomplete activity grant"
        );
        module.Services.AddSingleton(new AuthorableActivity(typeof(T), grantType, grantId));
    }

    internal static void AddIsolatedActivity<T>(
        this ActivityRegistry module,
        BlockDescriptor projection
    )
        where T : WorkflowBlock =>
        module.AddWorkflowActivity<T>(projection with { SupportsIsolation = true });

    /// <summary>Registers a workflow activity with an explicit descriptor.</summary>
    public static void AddWorkflowActivity<T>(
        this ActivityRegistry module,
        BlockDescriptor projection
    )
        where T : WorkflowBlock
    {
        module.Services.AddSingleton(new AuthorableActivity(typeof(T), null, null, projection));
    }

    internal static void LoadDescriptors(IServiceProvider services, Catalog catalog)
    {
        foreach (AuthorableActivity registration in services.GetServices<AuthorableActivity>())
        {
            string name = ActivityNamespaceAttribute.Name(registration.Type);
            BlockDescriptor descriptor = registration.Projection ?? DescribeBlock(
                registration,
                name,
                registration.Type.GetProperties()
                    .Where(p => p.IsDefined(typeof(InputAttribute)))
                    .Select(p => Describe(p, name))
                    .ToList()
            );
            catalog.RegisterActivity(descriptor with { NativeType = name });
        }
    }

    private static ActivityField Describe(PropertyInfo property, string name)
    {
        InputAttribute input = property.GetCustomAttribute<InputAttribute>()!;
        RangeAttribute? range = property.GetCustomAttribute<RangeAttribute>();
        StringLengthAttribute? length =
            property.GetCustomAttribute<StringLengthAttribute>();
        string fieldName = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
        bool reserved = fieldName is "id" or "type" or "version" or "settings";
        if (reserved || input.IsSensitive)
            throw new InvalidDataException($"Input cannot be authored: {property.Name}");
        JsonElement initial = JsonSerializer.SerializeToElement(input.DefaultValue);
        ActivityField field = property.PropertyType.GetGenericArguments().Single().Name switch
        {
            "Int32" when range?.Minimum is int min && range.Maximum is int max
                => new ActivityField(
                fieldName,
                "Int32",
                initial,
                min,
                max
            ),
            "Boolean" => new ActivityField(fieldName, "Boolean", initial),
            "String" when length != null && length.MaximumLength <= 8192
                => new ActivityField(
                fieldName,
                "String",
                initial,
                length.MinimumLength,
                length.MaximumLength
            ),
            _ => throw new InvalidDataException(
                $"Unsupported configuration schema for {name}.{property.Name}"
            )
        };
        if (!field.Accepts(
            initial
        ))
            throw new InvalidDataException(
            $"Invalid default for {property.Name}"
        );
        if (property.IsDefined(
            typeof(RegisteredToolReferenceAttribute)
        ))
            field = field with { ResourceType = "tool" };
        return field;
    }

    private static BlockDescriptor DescribeBlock(
        AuthorableActivity registration,
        string name,
        List<ActivityField> configuration
    )
    {
        string[] exits = registration.Type.GetCustomAttribute<FlowNodeAttribute>()?.Outcomes ?? [];
        if (exits.Length == 0 || exits.Any(e => !WorkflowDesign.Identifier(e)))
            throw new InvalidDataException(
                $"Invalid authorable outcomes for {name}"
            );
        Type? module = registration.Type.BaseType;
        while (module != null && !(module.IsGenericType
            && module.GetGenericTypeDefinition() == typeof(ModuleActivity<,>)))
            module = module.BaseType;
        JsonElement? runtimeInput = module == null ? (JsonElement?)null
            : NativeContracts.NativeSchema(
            module.GetGenericArguments()[
            0
        ]
        );
        JsonElement? runtimeOutput = module == null ? (JsonElement?)null
            : NativeContracts.NativeSchema(
            module.GetGenericArguments()[1]
        );
        return new(
            name,
            ["text"],
            exits,
            [],
            ["result"],
            Configuration: configuration.ToArray(),
            Version: 1,
            GrantType: registration.GrantType,
            GrantId: registration.GrantId,
            NativeType: name,
            InputSchema: runtimeInput,
            OutputSchema: runtimeOutput
        );
    }
}

file static class NativeContracts
{
    internal static JsonElement NativeSchema(Type type)
    {
        var options = new JsonSerializerOptions(
            WorkflowDesign.Json
        )
        { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict };
        options.MakeReadOnly(populateMissingResolver: true);
        try
        {
            JsonNode node = options.GetJsonSchemaAsNode(
                type,
                new JsonSchemaExporterOptions
                {
                    TreatNullObliviousAsNonNullable = true,
                    TransformSchemaNode = (context, schema) => Transform(context, schema, options)
                }
            );
            return ValueSchema.Compile(JsonSerializer.SerializeToElement(node)).Document;
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            throw new InvalidDataException(
                $"Unsupported native workflow contract {type.Name}: {error.Message}",
                error
            );
        }
    }
    private static JsonNode Transform(
        JsonSchemaExporterContext context,
        JsonNode schema,
        JsonSerializerOptions options
    )
    {
        if (schema is not JsonObject obj)
            return schema;
        Type native = Nullable.GetUnderlyingType(
            context.TypeInfo.Type
        ) ?? context.TypeInfo.Type;
        if (native == typeof(float) || native == typeof(Half))
            throw new InvalidDataException(
                "Use a portable number representation such as double or decimal."
            );
        if (native.IsEnum)
        {
            JsonNode?[] values = Enum.GetValues(
                native
            ).Cast<object>().Select(
                value => JsonSerializer.SerializeToNode(
                value,
                native,
                options
            )
            ).ToArray();
            obj["enum"] = new JsonArray(values);
            if (obj[
                "type"
            ] is JsonArray kinds && kinds.Any(
                k => k?.GetValue<string>() == "null"
            ))
                obj["enum"]!.AsArray().Add((JsonNode?)null);
        }
        (long Min, long Max)? bounds = Bounds(native);
        if (bounds is { } range)
        {
            obj["minimum"] = range.Min;
            obj["maximum"] = range.Max;
        }
        ApplyConstraints(context, obj, bounds);
        return obj;
    }

    private static readonly Dictionary<TypeCode, (long Min, long Max)> IntegerBounds = new()
    {
        [TypeCode.Byte] = (byte.MinValue, byte.MaxValue),
        [TypeCode.SByte] = (sbyte.MinValue, sbyte.MaxValue),
        [TypeCode.Int16] = (short.MinValue, short.MaxValue),
        [TypeCode.UInt16] = (ushort.MinValue, ushort.MaxValue),
        [TypeCode.Int32] = (int.MinValue, int.MaxValue),
        [TypeCode.UInt32] = (uint.MinValue, uint.MaxValue),
        [TypeCode.UInt64] = (0, ValueSchema.MaximumInteger)
    };

    private static (long Min, long Max)? Bounds(Type native) =>
        IntegerBounds.TryGetValue(Type.GetTypeCode(native), out (long, long) range) ? range : null;

    private static void ApplyConstraints(
        JsonSchemaExporterContext context,
        JsonObject obj,
        (long Min, long Max)? bounds
    )
    {
        foreach (object attribute in context.PropertyInfo?.AttributeProvider
            ?.GetCustomAttributes(
            typeof(ValidationAttribute),
            true
        ) ?? [])
        {
            switch (attribute)
            {
                case RangeAttribute
                { Minimum: int min, Maximum: int max } constraint
                    when !constraint.MinimumIsExclusive
                        && !constraint.MaximumIsExclusive
                        && bounds.HasValue:
                    obj["minimum"] = Math.Max(bounds.Value.Min, min);
                    obj["maximum"] = Math.Min(bounds.Value.Max, max);
                    break;
                default:
                    throw new InvalidDataException(
                        $"Unsupported native constraint on "
                            + $"{context.PropertyInfo!.Name}: "
                            + attribute.GetType().Name
                );
            }
        }
    }
}

/// <summary>Provides the base type for module-supplied workflow activities.</summary>
public abstract class ModuleActivity : WorkflowBlock;

/// <summary>Lets a provider or tool adapter encode its own protocol payloads.</summary>
public abstract class DynamicModuleActivity : ModuleActivity
{
    /// <summary>Invokes the adapter using its protocol input and returns the outcome.</summary>
    public abstract ValueTask<(string Output, string Outcome)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    );
}

internal interface ITypedModuleActivity
{
    ValueTask<(JsonElement Value, string Outcome)> InvokeValue(
        ActivityExecutionContext context,
        JsonElement value
    );
}

/// <summary>Defines a module activity with typed input and result values.</summary>
public abstract class ModuleActivity<TInput, TResult> : ModuleActivity, ITypedModuleActivity
{

    /// <summary>Evaluates the typed input and selects an activity outcome.</summary>
    protected abstract ValueTask<(TResult Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        TInput input
    );

    private static TInput ReadInput(JsonElement value)
    {
        try
        {
            return value.Deserialize<TInput>(WorkflowDesign.Json)!;
        }
        catch (JsonException) when (value.GetRawText().IndexOfAny(['.', 'e', 'E']) >= 0)
        {
            // CLR integral readers require an integer token. JSON Schema also accepts 1.0 and 1e0.
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream)) WriteNativeValue(writer, value);
            return JsonSerializer.Deserialize<TInput>(stream.ToArray(), WorkflowDesign.Json)!;
        }
    }

    private static void WriteNativeValue(Utf8JsonWriter writer, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Number when ValueSchema.Numeric(
                value,
                out decimal n
            ) && decimal.Truncate(
                n
            ) == n:
                writer.WriteNumberValue((long)n);
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (JsonElement item in value.EnumerateArray()) WriteNativeValue(writer, item);
                writer.WriteEndArray();
                break;
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (JsonProperty property in value.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    WriteNativeValue(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Undefined or JsonValueKind.String or JsonValueKind.Number
                or JsonValueKind.True:
            case JsonValueKind.False or JsonValueKind.Null:
            default:
                value.WriteTo(writer);
                break;
        }
    }

    async ValueTask<(JsonElement Value, string Outcome)> ITypedModuleActivity.InvokeValue(
        ActivityExecutionContext context,
        JsonElement value
    )
    {
        TInput? input = ReadInput(value);
        (TResult? result, string? outcome) = await Evaluate(context, input);
        return (JsonSerializer.SerializeToElement(result, WorkflowDesign.Json), outcome);
    }

}
