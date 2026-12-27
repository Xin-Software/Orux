namespace Orux.Contracts.Projections;

/// <summary>Projects associated data from memory terms.</summary>
public sealed class AssociatedProjection
{
    /// <summary>Gets the expectation.</summary>
    public string? Expectation { get; init; }
    /// <summary>Gets the reconsider when.</summary>
    public string? ReconsiderWhen { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the title.</summary>
    public string Title { get; init; } = null!;
    /// <summary>Gets the content.</summary>
    public string Content { get; init; } = null!;
}
