namespace Orux.Contracts.Projections;

/// <summary>Projects callable available data from procedure trials.</summary>
public sealed class CallableAvailableProjection
{
    /// <summary>Gets the grant identifier.</summary>
    public string GrantId { get; init; } = null!;
    /// <summary>Indicates whether creation applies.</summary>
    public bool Creation { get; init; }
}
