namespace Orux.Contracts.Projections;

/// <summary>Projects questions data from block questions.</summary>
public sealed class QuestionsProjection
{
    /// <summary>Gets the answer.</summary>
    public string? Answer { get; init; }
    /// <summary>Gets the session.</summary>
    public string? Session { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
    /// <summary>Gets the expires.</summary>
    public string Expires { get; init; } = null!;
    /// <summary>Gets the kind.</summary>
    public string Kind { get; init; } = null!;
    /// <summary>Gets the description.</summary>
    public string Description { get; init; } = null!;
    /// <summary>Gets the created.</summary>
    public string Created { get; init; } = null!;
    /// <summary>Indicates whether response omitted applies.</summary>
    public bool ResponseOmitted { get; init; }
    /// <summary>Gets the version.</summary>
    public string Version { get; init; } = null!;
    /// <summary>Gets the block.</summary>
    public string Block { get; init; } = null!;
    /// <summary>Gets the title.</summary>
    public string Title { get; init; } = null!;
    /// <summary>Gets the options.</summary>
    public string Options { get; init; } = null!;
}

/// <summary>Projects answered data from block questions.</summary>
public sealed class AnsweredProjection
{
    /// <summary>Gets the description.</summary>
    public string Description { get; init; } = null!;
    /// <summary>Gets the answer.</summary>
    public string Answer { get; init; } = null!;
}
