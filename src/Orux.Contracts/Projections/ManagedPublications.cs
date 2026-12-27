namespace Orux.Contracts.Projections;

/// <summary>Projects compare publication data from managed publications.</summary>
public sealed class ComparePublicationProjection
{
    /// <summary>Gets the previous.</summary>
    public string Previous { get; init; } = null!;
    /// <summary>Gets the author.</summary>
    public string Author { get; init; } = null!;
    /// <summary>Gets the rationale.</summary>
    public string Rationale { get; init; } = null!;
    /// <summary>Gets the evidence.</summary>
    public string Evidence { get; init; } = null!;
    /// <summary>Gets the created.</summary>
    public string Created { get; init; } = null!;
}
