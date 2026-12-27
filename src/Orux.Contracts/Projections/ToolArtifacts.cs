namespace Orux.Contracts.Projections;

/// <summary>Projects artifact page data from tool artifacts.</summary>
public sealed class ArtifactPageProjection
{
    /// <summary>Gets the content.</summary>
    public string Content { get; init; } = null!;
    /// <summary>Gets the length.</summary>
    public int Length { get; init; }
}

/// <summary>Projects tool artifacts data from tool artifacts.</summary>
public sealed class ToolArtifactsProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the size.</summary>
    public int Size { get; init; }
    /// <summary>Gets the expires.</summary>
    public long Expires { get; init; }
}
