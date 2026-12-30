using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Contracts;

/// <summary>Represents an API failure with an HTTP status and a stable error code.</summary>
/// <param name="status">The HTTP status code.</param>
/// <param name="code">The stable error code.</param>
public class ApiError(int status, string code) : Exception(code)
{
    /// <summary>Gets the HTTP status code.</summary>
    public int Status { get; } = status;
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
    string CreatedAt)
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
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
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
    string[] Workflows);
