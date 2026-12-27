namespace Orux.Contracts.Projections;

/// <summary>Projects annotations data from annotations.</summary>
public sealed class AnnotationsProjection
{
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the actor.</summary>
    public string Actor { get; init; } = null!;
    /// <summary>Gets the note.</summary>
    public string Note { get; init; } = null!;
}
