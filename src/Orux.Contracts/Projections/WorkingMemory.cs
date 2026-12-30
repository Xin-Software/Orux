using System.Text.Json.Serialization;

namespace Orux.Contracts.Projections;

/// <summary>Projects context history data from working memory.</summary>
public sealed class ContextSummaryProjection
{
    /// <summary>Gets the objective.</summary>
    public string Objective { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the level.</summary>
    public string Level { get; init; } = null!;
    /// <summary>Gets the cue.</summary>
    public string Cue { get; init; } = null!;
}

/// <summary>Projects find subjects data from working memory.</summary>
public sealed class FindSubjectsProjection
{
    /// <summary>Gets the record identifier.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = null!;
    /// <summary>Gets the objective.</summary>
    [JsonPropertyName("objective")]
    public string Objective { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    [JsonPropertyName("revision")]
    public long Revision { get; init; }
    /// <summary>Gets the cue.</summary>
    [JsonPropertyName("cue")]
    public string Cue { get; init; } = null!;
}

/// <summary>Projects older subjects data from working memory.</summary>
public sealed class OlderSubjectsProjection
{
    /// <summary>Gets the record identifier.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    [JsonPropertyName("revision")]
    public long Revision { get; init; }
    /// <summary>Gets the level.</summary>
    [JsonPropertyName("level")]
    public string Level { get; init; } = null!;
    /// <summary>Gets the visits.</summary>
    [JsonPropertyName("visits")]
    public long Visits { get; init; }
    /// <summary>Gets the last use.</summary>
    [JsonPropertyName("lastUse")]
    public string LastUse { get; init; } = null!;
    /// <summary>Gets the pending.</summary>
    [JsonPropertyName("pending")]
    public long Pending { get; init; }
    /// <summary>Indicates whether has obligations applies.</summary>
    [JsonPropertyName("hasObligations")]
    public bool HasObligations { get; init; }
}
