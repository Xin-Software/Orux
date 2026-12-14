using Orux.Core;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Nodes;
using Elsa.Extensions;
using Elsa.Features.Services;
using Elsa.Workflows;
using Elsa.Workflows.Models;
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
        this IModule module,
        string? grantType = null,
        string? grantId = null
    )
        where T : ModuleActivity
    {
        if ((grantType == null) != (grantId == null))
            throw new ArgumentException(
            "Incomplete activity grant"
        );
        module.AddActivity<T>();
        module.Services.AddSingleton(new AuthorableActivity(typeof(T), grantType, grantId));
    }

    /// <summary>Registers a workflow activity with an explicit descriptor.</summary>
    public static void AddWorkflowActivity<T>(this IModule module, BlockDescriptor projection)
        where T : WorkflowBlock
    {
        module.AddActivity<T>();
        module.Services.AddSingleton(new AuthorableActivity(typeof(T), null, null, projection));
    }

    internal static async Task LoadDescriptors(IServiceProvider services, Catalog catalog)
    {
        IActivityRegistryLookupService lookup =
            services.GetRequiredService<IActivityRegistryLookupService>();
        foreach (AuthorableActivity registration in services.GetServices<AuthorableActivity>())
        {
            ActivityDescriptor descriptor = await lookup.FindAsync(
                d => d.ClrType == registration.Type
            )
                ?? throw new InvalidDataException(
                    $"Missing Elsa descriptor for {registration.Type}"
                );
            if (registration.Projection is { } projection)
            {
                catalog.RegisterActivity(
                    projection with
                    {
                        NativeType = descriptor.TypeName,
                        Version = descriptor.Version
                    }
                );
                continue;
            }
            var configuration = new List<ActivityField>();
            foreach (InputDescriptor? input in descriptor.Inputs.Where(
                i => i.Name != nameof(
                WorkflowBlock.Settings
            )
            ))
            {
                PropertyInfo property = registration.Type.GetProperty(input.Name)!;
                RangeAttribute? range = property.GetCustomAttribute<RangeAttribute>();
                StringLengthAttribute? length =
                    property.GetCustomAttribute<StringLengthAttribute>();
                string fieldName = JsonNamingPolicy.CamelCase.ConvertName(input.Name);
                if (fieldName is "id" or "type" or "version" or "settings" || input.IsSensitive)
                    throw new InvalidDataException($"Input cannot be authored: {input.Name}");
                JsonElement initial = JsonSerializer.SerializeToElement(input.DefaultValue);
                ActivityField field = input.Type.Name switch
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
                        $"Unsupported configuration schema for {descriptor.TypeName}.{input.Name}"
                    )
                };
                if (!field.Accepts(
                    initial
                ))
                    throw new InvalidDataException(
                    $"Invalid default for {input.Name}"
                );
                if (property.IsDefined(
                    typeof(RegisteredToolReferenceAttribute)
                ))
                    field = field with { ResourceType = "tool" };
                configuration.Add(field);
            }
            string[] exits = descriptor.Ports.Where(
                p => p.Name != nameof(
                WorkflowBlock.Operation
            )
            ).Select(
                p => p.Name
            ).ToArray();
            if (exits.Length == 0 || exits.Any(e => !WorkflowDesign.Identifier(e)))
                throw new InvalidDataException(
                    $"Invalid authorable outcomes for {descriptor.TypeName}"
                );
            Type? module = registration.Type.BaseType;
            while (module != null && !(module.IsGenericType
                && module.GetGenericTypeDefinition() == typeof(ModuleActivity<,>)))
                module = module.BaseType;
            JsonElement? runtimeInput = module == null ? (JsonElement?)null : NativeSchema(
                module.GetGenericArguments()[
                0
            ]
            );
            JsonElement? runtimeOutput = module == null ? (JsonElement?)null : NativeSchema(
                descriptor.Outputs.Single(
                o => o.Name == "Result"
            ).Type
            );
            catalog.RegisterActivity(
                new(
                descriptor.TypeName,
                ["text"],
                exits,
                [],
                ["result"],
                Configuration: configuration.ToArray(),
                Version: descriptor.Version,
                GrantType: registration.GrantType,
                GrantId: registration.GrantId,
                NativeType: descriptor.TypeName,
                InputSchema: runtimeInput,
                OutputSchema: runtimeOutput
            )
            );
        }
    }

    private static JsonElement NativeSchema(Type type)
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
                    TransformSchemaNode = (context, schema) =>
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
                        (long Min, long Max)? bounds = Type.GetTypeCode(native) switch
                        {
                            TypeCode.Byte => (byte.MinValue, byte.MaxValue),
                            TypeCode.SByte => (sbyte.MinValue, sbyte.MaxValue),
                            TypeCode.Int16 => (short.MinValue, short.MaxValue),
                            TypeCode.UInt16 => (ushort.MinValue, ushort.MaxValue),
                            TypeCode.Int32 => (int.MinValue, int.MaxValue),
                            TypeCode.UInt32 => (uint.MinValue, uint.MaxValue),
                            TypeCode.UInt64 => (0, ValueSchema.MaximumInteger),
                            TypeCode.Empty or TypeCode.Object or TypeCode.DBNull or TypeCode.Boolean
                                or TypeCode.Char or TypeCode.Int64 or TypeCode.Single
                                or TypeCode.Double or TypeCode.Decimal or TypeCode.DateTime
                                or TypeCode.String => null,
                            _ => null
                        };
                        if (bounds is { } range)
                        {
                            obj[
                            "minimum"
                        ] = range.Min; obj[
                            "maximum"
                        ] = range.Max;
                        }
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
                        return obj;
                    }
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
    /// <summary>Gets or sets the activity’s typed result output.</summary>
    [Elsa.Workflows.Attributes.Output]
    public Output<TResult> Result { get; set; } = new();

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
                or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null:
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
        context.Set(Result, result);
        return (JsonSerializer.SerializeToElement(result, WorkflowDesign.Json), outcome);
    }

}
