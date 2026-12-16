using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Core;

/// <summary>Represents an API failure with an HTTP status and a stable error code.</summary>
/// <param name="status">The HTTP status code.</param>
/// <param name="code">The stable error code.</param>
public class ApiError(int status, string code) : Exception(code)
{
    /// <summary>Gets the HTTP status code.</summary>
    public int Status { get; } = status;
}

/// <summary>Describes a workflow run and its current state.</summary>
/// <param name="RunId">The run identifier.</param>
/// <param name="Workflow">The workflow name.</param>
/// <param name="WorkflowVersion">The workflow version used for the run.</param>
/// <param name="State">The run state.</param>
/// <param name="CreatedAt">The timestamp when the run was created.</param>
/// <param name="Result">The legacy text result, when available.</param>
/// <param name="SessionId">The associated session identifier, when present.</param>
public sealed record Run(
    string RunId,
    string Workflow,
    string WorkflowVersion,
    string State,
    string CreatedAt,
    [property: JsonIgnore] string? Result,
    string? SessionId
)
{
    /// <summary>Gets the typed result when present or the legacy text result.</summary>
    [JsonPropertyName("result")]
    public object? PublicResult =>
        TypedResult.ValueKind == JsonValueKind.Undefined ? Result : TypedResult;
    /// <summary>Gets the typed workflow result.</summary>
    [JsonIgnore]
    public JsonElement TypedResult { get; init; }
    /// <summary>Gets whether a typed result is present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HasTypedResult => TypedResult.ValueKind != JsonValueKind.Undefined;

    /// <summary>Gets the resource ownership status for this run.</summary>
    [System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    )]
    public CheckoutStatus? Checkout { get; init; }

    /// <summary>Indicates that the result exceeds the list preview limit.</summary>
    [System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
    )]
    public bool ResultOmitted { get; init; }

    /// <summary>Gets the diagnostic reason associated with the run state.</summary>
    public string? Reason { get; init; }
    /// <summary>Gets the named workflow outcome, when present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Outcome { get; init; }
}
/// <summary>Describes a choice offered in a workflow interaction.</summary>
/// <param name="Id">The option identifier.</param>
/// <param name="Label">The display label.</param>
public sealed record DecisionOption(string Id, string Label);

/// <summary>Describes a workflow interaction awaiting or recording a decision.</summary>
/// <param name="InteractionId">The interaction identifier.</param>
/// <param name="RunId">The associated run identifier.</param>
/// <param name="Revision">The interaction revision.</param>
/// <param name="State">The interaction state.</param>
/// <param name="Response">The recorded response, when present.</param>
/// <param name="ExpiresAt">The time after which the decision expires.</param>
/// <param name="Kind">The interaction kind.</param>
/// <param name="Description">The details displayed to the respondent.</param>
/// <param name="CreatedAt">The creation timestamp.</param>
public sealed record Decision(
    string InteractionId,
    string RunId,
    long Revision,
    string State,
    string? Response,
    string ExpiresAt,
    string Kind,
    string Description,
    string CreatedAt
)
{
    /// <summary>Gets the session that started the root execution, when present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SessionId { get; init; }

    /// <summary>Gets the question supplied by the workflow.</summary>
    [JsonIgnore]
    public string? Question { get; init; }
    /// <summary>Gets the choices supplied by the workflow, when present.</summary>
    [JsonIgnore]
    public string[]? Choices { get; init; }
    /// <summary>Gets the title shown to the respondent.</summary>
    public string Title => Question ?? Kind switch
    {
        "confirm" => "Confirm request",
        "live-agent" => "Approve service_name tool",
        "choice" => "Select a mode",
        "structured" => "Provide an answer",
        _ => "Enter a response"
    };
    /// <summary>Gets the schema used to validate a structured response.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? ResponseSchema { get; init; }

    /// <summary>Indicates that the response exceeds the preview limit.</summary>
    [System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
    )]
    public bool ResponseOmitted { get; init; }

    /// <summary>Gets the operation associated with this interaction, when present.</summary>
    public string? Operation => Kind == "live-agent" ? "service_name:{}" : null;
    /// <summary>Gets the structured descriptors for the available options.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DecisionOption[]? OptionDescriptors { get; init; }
    /// <summary>Gets the available response options.</summary>
    public string[] Options => Choices ?? Kind switch
    {
        "confirm" or "live-agent" => ["approve", "reject"],
        "choice" => ["draft", "review"],
        _ => []
    };
}


/// <summary>Validates and reads fields from JSON request objects.</summary>
public static class Fields
{
    /// <summary>Requires an object with only the allowed fields and no duplicate keys.</summary>
    public static void Object(JsonElement data, params string[] allowed)
    {
        if (data.ValueKind != JsonValueKind.Object)
            throw new ApiError(422, "expected_object");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonProperty field in data.EnumerateObject())
            if (!allowed.Contains(field.Name) || !seen.Add(field.Name))
                throw new ApiError(422, "unexpected_field");
    }

    /// <summary>Validates an idempotency key and returns its original value.</summary>
    public static string Key(
        string? key
    ) => key is { Length: > 0 and <= 128 } && key.All(
        c => c is >= '!' and <= '~'
    )
        ? key : throw new ApiError(422, "invalid_idempotency_key");

    /// <summary>Reads an optional string field and validates its length.</summary>
    public static string? Text(JsonElement data, string name, int max)
    {
        if (!data.TryGetProperty(name, out JsonElement field))
            return null;
        if (field.ValueKind != JsonValueKind.String
            || field.GetString() is not { } value
            || value.Length > max)
            throw new ApiError(422, "invalid_" + name);
        return value;
    }

    /// <summary>Reads a nonnegative integer field or returns the supplied fallback.</summary>
    public static long Number(JsonElement data, string name, long fallback)
    {
        if (!data.TryGetProperty(name, out JsonElement field))
            return fallback;
        if (field.ValueKind != JsonValueKind.Number
            || !field.TryGetInt64(out long value)
            || value < 0)
            throw new ApiError(
            422,
            "invalid_" + name
        );
        return value;
    }
}

/// <summary>Identifies a model that the host exposes for selected workflows.</summary>
/// <param name="Id">The model choice identifier.</param>
/// <param name="Provider">The registered provider connection.</param>
/// <param name="Model">The model identifier sent to the provider.</param>
/// <param name="Revision">The model choice revision.</param>
/// <param name="Workflows">The workflows for which the model is available.</param>
public sealed record ModelChoice(
    string Id,
    string Provider,
    string Model,
    string Revision,
    string[] Workflows
);
