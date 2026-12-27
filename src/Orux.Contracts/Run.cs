using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Contracts;

/// <summary>Describes a workflow run and its current state.</summary>
/// <param name="RunId">The run identifier.</param>
/// <param name="Workflow">The workflow name.</param>
/// <param name="WorkflowVersion">The workflow version used for the run.</param>
/// <param name="State">The run state.</param>
/// <param name="CreatedAt">The timestamp when the run was created.</param>
/// <param name="Result">The JSON result, when available.</param>
/// <param name="SessionId">The associated session identifier, when present.</param>
public sealed record Run(
    string RunId,
    string Workflow,
    string WorkflowVersion,
    string State,
    string CreatedAt,
    JsonElement? Result,
    string? SessionId)
{
    /// <summary>Gets whether a typed result is present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HasTypedResult => Result.HasValue;

    /// <summary>Gets the resource ownership status for this run.</summary>
    [JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CheckoutStatus? Checkout { get; init; }

    /// <summary>Indicates that the result exceeds the list preview limit.</summary>
    [JsonIgnore(
        Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ResultOmitted { get; init; }

    /// <summary>Gets the diagnostic reason associated with the run state.</summary>
    public string? Reason { get; init; }
    /// <summary>Gets the named workflow outcome, when present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Outcome { get; init; }
}

/// <summary>Reports checkout ownership and resource generations.</summary>
public sealed record CheckoutStatus(
    bool Held,
    bool Waiting,
    bool PotentiallyModified,
    Dictionary<string, long> Generations);
