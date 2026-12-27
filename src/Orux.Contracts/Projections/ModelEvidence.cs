namespace Orux.Contracts.Projections;

/// <summary>Projects model evidence data from model evidence.</summary>
public sealed class ModelEvidenceProjection
{
    /// <summary>Gets the parts.</summary>
    public string? Parts { get; init; }
    /// <summary>Gets the availability.</summary>
    public string Availability { get; init; } = null!;
}
