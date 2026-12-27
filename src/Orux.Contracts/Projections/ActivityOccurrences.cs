namespace Orux.Contracts.Projections;

/// <summary>Projects occurrence data from activity occurrences.</summary>
public sealed class OccurrenceProjection
{
    /// <summary>Gets the title.</summary>
    public string? Title { get; init; }
    /// <summary>Gets the result case.</summary>
    public string? ResultCase { get; init; }
    /// <summary>Gets the behavior.</summary>
    public string? Behavior { get; init; }
    /// <summary>Gets the completed.</summary>
    public string? Completed { get; init; }
    /// <summary>Gets the provenance.</summary>
    public string? Provenance { get; init; }
    /// <summary>Gets the binding.</summary>
    public string? Binding { get; init; }
    /// <summary>Gets the visit.</summary>
    public string Visit { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the block.</summary>
    public string Block { get; init; } = null!;
    /// <summary>Gets the number.</summary>
    public int Number { get; init; }
    /// <summary>Gets the status.</summary>
    public string Status { get; init; } = null!;
    /// <summary>Gets the outcomes.</summary>
    public string Outcomes { get; init; } = null!;
    /// <summary>Gets the started.</summary>
    public string Started { get; init; } = null!;
    /// <summary>Gets the updated.</summary>
    public string Updated { get; init; } = null!;
    /// <summary>Gets the duration.</summary>
    public double Duration { get; init; }
    /// <summary>Gets the activations.</summary>
    public int Activations { get; init; }
    /// <summary>Gets the phases.</summary>
    public string Phases { get; init; } = null!;
}
