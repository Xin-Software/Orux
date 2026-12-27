namespace Orux.Contracts.Projections;

/// <summary>Projects commit procedure data from procedure decisions.</summary>
public sealed class CommitProcedureProjection
{
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the decision.</summary>
    public string Decision { get; init; } = null!;
}
