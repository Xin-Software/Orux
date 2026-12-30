using System.Text.Json.Serialization;

namespace Orux.Contracts.Projections;

/// <summary>Projects discovery block data from discovery items.</summary>
public sealed class DiscoveryBlockProjection
{
    /// <summary>Gets the route.</summary>
    public string? Route { get; init; }
    /// <summary>Gets the thread.</summary>
    public string Thread { get; init; } = null!;
    /// <summary>Gets the position.</summary>
    public long Position { get; init; }
}

/// <summary>Projects assessments data from discovery items.</summary>
public sealed class AssessmentsProjection
{
    /// <summary>Gets the priority.</summary>
    public string? Priority { get; init; }
    /// <summary>Gets the decision.</summary>
    public string? Decision { get; init; }
    /// <summary>Gets the topic.</summary>
    public string Topic { get; init; } = null!;
    /// <summary>Gets the motivation.</summary>
    public string Motivation { get; init; } = null!;
    /// <summary>Gets the origins.</summary>
    public int Origins { get; init; }
    /// <summary>Gets the origin.</summary>
    public string Origin { get; init; } = null!;
}

/// <summary>Projects discovery view data from discovery items.</summary>
public sealed class DiscoveryItemsDiscoveryViewProjection
{
    /// <summary>Gets the subject.</summary>
    public string? Subject { get; init; }
    /// <summary>Gets the parent.</summary>
    public string? Parent { get; init; }
    /// <summary>Gets the interest.</summary>
    public string? Interest { get; init; }
    /// <summary>Gets the message.</summary>
    public string? Message { get; init; }
    /// <summary>Gets the reply.</summary>
    public string? Reply { get; init; }
    /// <summary>Gets the run.</summary>
    public string? Run { get; init; }
    /// <summary>Gets the previous.</summary>
    public string? Previous { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the origin.</summary>
    public string Origin { get; init; } = null!;
    /// <summary>Gets the reason.</summary>
    public string Reason { get; init; } = null!;
    /// <summary>Gets the reference.</summary>
    public string Reference { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
}

/// <summary>Projects link turns data from discovery items.</summary>
public sealed class DiscoveryItemsLinkTurnsProjection
{
    /// <summary>Gets the route.</summary>
    public string? Route { get; init; }
    /// <summary>Gets the thread.</summary>
    public string Thread { get; init; } = null!;
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
}

/// <summary>Projects discovery status data from discovery items.</summary>
public sealed class DiscoveryStatusProjection
{
    /// <summary>Gets the subject.</summary>
    public string? Subject { get; init; }
    /// <summary>Gets the reference.</summary>
    public string? Reference { get; init; }
    /// <summary>Gets the parent.</summary>
    public string? Parent { get; init; }
    /// <summary>Gets the run.</summary>
    public string? Run { get; init; }
    /// <summary>Gets the detail.</summary>
    public string? Detail { get; init; }
    /// <summary>Gets the priority.</summary>
    public string? Priority { get; init; }
    /// <summary>Gets the opportunity.</summary>
    public string? Opportunity { get; init; }
    /// <summary>Gets the decision.</summary>
    public string? Decision { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the origin.</summary>
    public string Origin { get; init; } = null!;
    /// <summary>Gets the reason.</summary>
    public string Reason { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
    /// <summary>Gets the attempts.</summary>
    public int Attempts { get; init; }
    /// <summary>Gets the created.</summary>
    public long Created { get; init; }
    /// <summary>Gets the due.</summary>
    public long Due { get; init; }
    /// <summary>Gets the step.</summary>
    public int Step { get; init; }
    /// <summary>Gets the failures.</summary>
    public int Failures { get; init; }
}

/// <summary>Projects investigation costs data from discovery items.</summary>
public sealed class InvestigationCostsProjection
{
    /// <summary>Gets the topic.</summary>
    [JsonPropertyName("topic")]
    public string Topic { get; init; } = null!;
    /// <summary>Gets the tokens.</summary>
    [JsonPropertyName("tokens")]
    public long Tokens { get; init; }
    /// <summary>Gets the unsettled.</summary>
    [JsonPropertyName("unsettled")]
    public long Unsettled { get; init; }
    /// <summary>Gets the input tokens.</summary>
    [JsonPropertyName("inputTokens")]
    public long InputTokens { get; init; }
    /// <summary>Gets the output tokens.</summary>
    [JsonPropertyName("outputTokens")]
    public long OutputTokens { get; init; }
}

/// <summary>Projects opportunities data from discovery items.</summary>
public sealed class DiscoveryItemsOpportunitiesProjection
{
    /// <summary>Gets the key.</summary>
    public string Key { get; init; } = null!;
    /// <summary>Gets the reply.</summary>
    public string Reply { get; init; } = null!;
}
