namespace Orux.Contracts.Projections;

/// <summary>Projects source edges data from focus episodes.</summary>
public sealed class SourceEdgesProjection
{
    /// <summary>Gets the kind.</summary>
    public string Kind { get; init; } = null!;
    /// <summary>Gets the target.</summary>
    public string Target { get; init; } = null!;
}

/// <summary>Projects context history data from focus episodes.</summary>
public sealed class FocusEpisodesContextHistoryProjection
{
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
    /// <summary>Gets the reply.</summary>
    public string Reply { get; init; } = null!;
    /// <summary>Indicates whether processed applies.</summary>
    public bool Processed { get; init; }
    /// <summary>Indicates whether archived applies.</summary>
    public bool Archived { get; init; }
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
}

/// <summary>Projects experiences data from focus episodes.</summary>
public sealed class ExperiencesProjection
{
    /// <summary>Gets the prediction.</summary>
    public string? Prediction { get; init; }
    /// <summary>Gets the evaluation.</summary>
    public string? Evaluation { get; init; }
    /// <summary>Gets the observation.</summary>
    public string? Observation { get; init; }
    /// <summary>Gets the desired outcome.</summary>
    public string? DesiredOutcome { get; init; }
    /// <summary>Gets the confidence.</summary>
    public long? Confidence { get; init; }
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the focus.</summary>
    public string Focus { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the created.</summary>
    public string Created { get; init; } = null!;
    /// <summary>Gets the excerpt.</summary>
    public string Excerpt { get; init; } = null!;
}

/// <summary>Projects related episodes data from focus episodes.</summary>
public sealed class RelatedEpisodesProjection
{
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the focus.</summary>
    public string Focus { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
    /// <summary>Gets the reply.</summary>
    public string Reply { get; init; } = null!;
    /// <summary>Indicates whether truncated applies.</summary>
    public bool Truncated { get; init; }
}

/// <summary>Projects attention data from focus episodes.</summary>
public sealed class AttentionProjection
{
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
    /// <summary>Gets the reply.</summary>
    public string Reply { get; init; } = null!;
}

/// <summary>Projects accesses data from focus episodes.</summary>
public sealed class AccessesProjection
{
    /// <summary>Gets the accessed.</summary>
    public string? Accessed { get; init; }
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
}

/// <summary>Projects working contexts data from focus episodes.</summary>
public sealed class WorkingContextsProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the objective.</summary>
    public string Objective { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the level.</summary>
    public string Level { get; init; } = null!;
    /// <summary>Gets the size.</summary>
    public long Size { get; init; }
    /// <summary>Gets the cue.</summary>
    public string Cue { get; init; } = null!;
    /// <summary>Gets the visits.</summary>
    public long Visits { get; init; }
    /// <summary>Gets the last use.</summary>
    public string LastUse { get; init; } = null!;
    /// <summary>Gets the intervening.</summary>
    public long Intervening { get; init; }
    /// <summary>Gets the pending.</summary>
    public long Pending { get; init; }
}

/// <summary>Projects attention cues data from focus episodes.</summary>
public sealed class AttentionCuesProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the objective.</summary>
    public string Objective { get; init; } = null!;
    /// <summary>Gets the revision.</summary>
    public long Revision { get; init; }
    /// <summary>Gets the cue.</summary>
    public string Cue { get; init; } = null!;
    /// <summary>Gets the pending.</summary>
    public long Pending { get; init; }
    /// <summary>Gets the count.</summary>
    public long Count { get; init; }
    /// <summary>Gets the bytes.</summary>
    public long Bytes { get; init; }
}
