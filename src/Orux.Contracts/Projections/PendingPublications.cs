namespace Orux.Contracts.Projections;

/// <summary>Projects complete publication data from pending publications.</summary>
public sealed class CompletePublicationProjection
{
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the design.</summary>
    public string Design { get; init; } = null!;
}
