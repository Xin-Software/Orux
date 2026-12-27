namespace Orux.Contracts.Projections;

/// <summary>Projects task samples data from task updates.</summary>
public sealed class TaskSamplesProjection
{
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the created.</summary>
    public long Created { get; init; }
    /// <summary>Gets the record.</summary>
    public string Record { get; init; } = null!;
}

/// <summary>Projects task objective task samples data from task updates.</summary>
public sealed class TaskObjectiveTaskSamplesProjection
{
    /// <summary>Gets the task.</summary>
    public string Task { get; init; } = null!;
    /// <summary>Gets the objective.</summary>
    public string Objective { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
}
