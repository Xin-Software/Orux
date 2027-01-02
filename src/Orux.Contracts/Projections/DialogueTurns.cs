namespace Orux.Contracts.Projections;

/// <summary>Projects activate dialogue data from dialogue turns.</summary>
public sealed class ActivateDialogueProjection
{
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
    /// <summary>Indicates whether linked applies.</summary>
    public bool Linked { get; init; }
}

/// <summary>Projects exchange data from dialogue turns.</summary>
public sealed class ExchangeProjection
{
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
    /// <summary>Gets the reply.</summary>
    public string Reply { get; init; } = null!;
    /// <summary>Indicates whether match applies.</summary>
    public bool Match { get; init; }
    /// <summary>Gets the kind.</summary>
    public string Kind { get; init; } = null!;
    /// <summary>Gets the origin.</summary>
    public string Origin { get; init; } = null!;
}

/// <summary>Projects recent turns data from dialogue turns.</summary>
public sealed class RecentTurnsProjection
{
    /// <summary>Gets the exchange sequence.</summary>
    public long Seq { get; init; }
    /// <summary>Gets completed tool interactions in execution order.</summary>
    public string? Calls { get; init; }
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
    /// <summary>Gets the reply.</summary>
    public string Reply { get; init; } = null!;
}

/// <summary>Projects relationship history data from dialogue turns.</summary>
public sealed class RelationshipHistoryProjection
{
    /// <summary>Gets the route.</summary>
    public string? Route { get; init; }
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the related seq.</summary>
    public long RelatedSeq { get; init; }
    /// <summary>Gets the thread.</summary>
    public string Thread { get; init; } = null!;
}

/// <summary>Projects link turns data from dialogue turns.</summary>
public sealed class DialogueTurnsLinkTurnsProjection
{
    /// <summary>Gets the reply.</summary>
    public string? Reply { get; init; }
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
}

/// <summary>Projects suggest correction data from dialogue turns.</summary>
public sealed class SuggestCorrectionProjection
{
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
}

/// <summary>Projects index dialogue links data from dialogue turns.</summary>
public sealed class IndexDialogueLinksProjection
{
    /// <summary>Gets the route.</summary>
    public string? Route { get; init; }
    /// <summary>Gets the sequence number.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the thread.</summary>
    public string Thread { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
}

/// <summary>Projects extract block data from dialogue turns.</summary>
public sealed class ExtractBlockProjection
{
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the message.</summary>
    public string Message { get; init; } = null!;
    /// <summary>Gets the reply.</summary>
    public string Reply { get; init; } = null!;
}

/// <summary>Reads settled evidence from the original ledger without copying its payloads.</summary>
public sealed class ExperienceProjection
{
    /// <summary>Gets the settlement sequence.</summary>
    public long Seq { get; init; }
    /// <summary>Gets the source event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the execution identifier.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the source conversation.</summary>
    public string Thread { get; init; } = null!;
    /// <summary>Gets the operator request.</summary>
    public string Message { get; init; } = null!;
    /// <summary>Gets the completed reply.</summary>
    public string Reply { get; init; } = null!;
    /// <summary>Gets the number of retrieval receipts for this exchange.</summary>
    public int Searches { get; init; }
    /// <summary>Gets how often a retrieval returned no sources.</summary>
    public int EmptySearches { get; init; }
    /// <summary>Gets the ordered call receipts and captured results.</summary>
    public string Tools { get; init; } = null!;
}
