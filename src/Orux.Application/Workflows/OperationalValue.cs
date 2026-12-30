using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Application.Workflows;

// Runtime-only cases. Schema export continues to describe the module's TInput/TResult.
/// <summary>Carries successful data.</summary>
public sealed record Successful<T>(T Value);
/// <summary>Carries failure evidence data.</summary>
public sealed record FailureEvidence(string RunId, string VisitId);
/// <summary>Carries operational failure data.</summary>
public sealed record OperationalFailure(
    string Code,
    string Message,
    FailureEvidence? Evidence = null);
/// <summary>Carries operational cancelled data.</summary>
public sealed record OperationalCancelled(string SourceId, FailureEvidence Evidence);

/// <summary>Returns the operational value.</summary>
[JsonConverter(typeof(OperationalValueConverter))]
public union OperationalValue<T>(Successful<T>, OperationalFailure, OperationalCancelled);

// Native union JSON is not a durable discriminator: an application object can have the
// same shape as an operational case. Never infer the case from ordinary JSON properties.
internal sealed class OperationalValueConverter : JsonConverterFactory
{
    public override bool CanConvert(
        Type type) =>
            type.IsGenericType && type.GetGenericTypeDefinition() == typeof(OperationalValue<>);

    public override JsonConverter CreateConverter(Type type, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(
            typeof(Converter<>).MakeGenericType(type.GetGenericArguments()))!;

    private sealed class Converter<T> : JsonConverter<OperationalValue<T>>
    {
        public override OperationalValue<T> Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            using JsonDocument document = JsonDocument.ParseValue(ref reader);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new JsonException("Invalid operational value envelope.");
            if (!ValidEnvelope(root) || !root.TryGetProperty("case", out JsonElement kind) ||
                kind.ValueKind != JsonValueKind.String ||
                !root.TryGetProperty("payload", out JsonElement payload))
                throw new JsonException("Invalid operational value envelope.");
            return kind.GetString() switch
            {
                "success" => new Successful<T>(payload.Deserialize<T>(options)!),
                "failure" => ReadFailure(payload, options),
                "cancelled" => ReadCancelled(payload, options),
                _ => throw new JsonException("Unknown operational value case.")
            };
        }

        private static bool ValidEnvelope(JsonElement root)
        {
            JsonProperty[] fields = root.EnumerateObject().ToArray();
            if (fields.Length != 3 ||
                fields.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() != 3)
                return false;
            return root.TryGetProperty("version", out JsonElement version)
                && version.ValueKind == JsonValueKind.Number
                && version.TryGetInt32(out int number) && number == 1;
        }

        private static OperationalFailure ReadFailure(
            JsonElement payload,
            JsonSerializerOptions options)
        {
            OperationalFailure? value = payload.Deserialize<OperationalFailure>(options);
            if (value == null || !ValidText(value.Code, 128) || !ValidText(value.Message, 2048)
                || !OptionalEvidence(value.Evidence))
                throw new JsonException("Invalid operational failure.");
            return value;
        }

        private static OperationalCancelled ReadCancelled(
            JsonElement payload,
            JsonSerializerOptions options)
        {
            OperationalCancelled? value = payload.Deserialize<OperationalCancelled>(options);
            if (value == null || !WorkflowDesign.Identifier(value.SourceId) ||
                !ValidEvidence(value.Evidence))
                throw new JsonException("Invalid operational cancellation.");
            return value;
        }

        private static bool OptionalEvidence(FailureEvidence? evidence) =>
            evidence == null || ValidEvidence(evidence);

        private static bool ValidEvidence(FailureEvidence? evidence) => evidence != null
            && ValidText(evidence.RunId, 128) && ValidText(evidence.VisitId, 128);

        private static bool ValidText(string? value, int maximum) =>
            !string.IsNullOrWhiteSpace(value) && value.Length <= maximum;

        public override void Write(
            Utf8JsonWriter writer,
            OperationalValue<T> value,
            JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", 1);
            switch (value)
            {
                case Successful<T> success:
                    writer.WriteString("case", "success");
                    writer.WritePropertyName("payload");
                    JsonSerializer.Serialize(writer, success.Value, options);
                    break;
                case OperationalFailure failure:
                    writer.WriteString("case", "failure");
                    writer.WritePropertyName("payload");
                    JsonSerializer.Serialize(writer, failure, options);
                    break;
                case OperationalCancelled cancelled:
                    writer.WriteString("case", "cancelled");
                    writer.WritePropertyName("payload");
                    JsonSerializer.Serialize(writer, cancelled, options);
                    break;
                default:
                    throw new JsonException("An uninitialised union is not a produced value.");
            }
            writer.WriteEndObject();
        }
    }
}

internal static class FunctionalBinding
{
    internal static OperationalValue<TResult> Map<TInput, TResult>(
        OperationalValue<TInput> input,
        Func<TInput, OperationalValue<TResult>> execute) => input switch
        {
            Successful<TInput> success => execute(success.Value),
            OperationalFailure failure => failure,
            OperationalCancelled cancelled => cancelled,
            _ => throw new InvalidOperationException(
                "A missing input cannot be functionally bound.")
        };

    // No catch-all exception handling: infrastructure faults and uncertainty remain faults.
    internal static async ValueTask<OperationalValue<TResult>> Bind<TInput, TResult>(
        OperationalValue<TInput> input,
        Func<TInput, ValueTask<OperationalValue<TResult>>> execute,
        Func<OperationalFailure, ValueTask<OperationalValue<TResult>>>? recover = null) =>
            input switch
            {
                Successful<TInput> success => await execute(success.Value),
                OperationalFailure failure => recover == null ? failure : await recover(failure),
                OperationalCancelled cancelled => cancelled,
                _ => throw new InvalidOperationException(
                    "A missing input cannot be functionally bound.")
            };
}

/// <summary>Carries operational input data.</summary>
public sealed record OperationalInput(
    string Id,
    bool Required,
    OperationalValue<JsonElement>? Value);
/// <summary>Carries unsuccessful input data.</summary>
public sealed record UnsuccessfulInput(string Id, OperationalValue<JsonElement> Value);
/// <summary>Carries bound inputs data.</summary>
public sealed record BoundInputs(
    OperationalValue<IReadOnlyDictionary<string, JsonElement>> Value,
    UnsuccessfulInput[] Contributions);

/// <summary>Provides functional inputs operations.</summary>
public static class FunctionalInputs
{
    // Stable identities, not arrival order, select among equivalent operational cases.
    // The complete unsuccessful set is retained for evidence by the execution adapter.
    /// <summary>Resolves the supplied references.</summary>
    public static BoundInputs Resolve(IEnumerable<OperationalInput> inputs)
    {
        OperationalInput[] ordered = inputs.OrderBy(
            input => input.Id,
            StringComparer.Ordinal).ToArray();
        if (ordered.Length > 256 ||
            ordered.Select(input => input.Id).Distinct(StringComparer.Ordinal).Count() !=
                ordered.Length ||
            ordered.Any(input => string.IsNullOrWhiteSpace(input.Id)))
            throw new InvalidDataException("Invalid input identities.");
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var unsuccessful = new List<UnsuccessfulInput>();
        foreach (OperationalInput? input in ordered)
        {
            if (input.Value == null)
            {
                if (input.Required)
                    throw new InvalidDataException("A required input is missing.");
                continue;
            }
            switch (input.Value.Value)
            {
                case Successful<JsonElement> success
                    when success.Value.ValueKind != JsonValueKind.Undefined:
                    values.Add(input.Id, success.Value);
                    break;
                case OperationalFailure or OperationalCancelled:
                    unsuccessful.Add(new(input.Id, input.Value.Value));
                    break;
                default:
                    throw new InvalidDataException(
                        "An uninitialised input is not a produced value.");
            }
        }
        return Combine(values, unsuccessful);
    }

    private static BoundInputs Combine(
        Dictionary<string, JsonElement> values,
        List<UnsuccessfulInput> unsuccessful)
    {
        foreach (UnsuccessfulInput input in unsuccessful)
            if (input.Value is OperationalFailure failure)
                return new(failure, unsuccessful.ToArray());
        foreach (UnsuccessfulInput input in unsuccessful)
            if (input.Value is OperationalCancelled cancelled)
                return new(cancelled, unsuccessful.ToArray());
        return new(new Successful<IReadOnlyDictionary<string, JsonElement>>(values), []);
    }
}
