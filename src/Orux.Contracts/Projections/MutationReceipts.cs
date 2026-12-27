namespace Orux.Contracts.Projections;

/// <summary>Projects prior mutation data from mutation receipts.</summary>
public sealed class PriorMutationProjection
{
    /// <summary>Gets the variable.</summary>
    public string Variable { get; init; } = null!;
    /// <summary>Gets the value.</summary>
    public string Value { get; init; } = null!;
}
