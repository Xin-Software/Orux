namespace Orux.Core.Storage;

/// <summary>Defines storage operations for dialogue turns.</summary>
public abstract class DialogueTurnsMap
{
    /// <summary>Projects activate dialogue data from dialogue turns.</summary>
    public sealed class ActivateDialogueRow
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
    public sealed class ExchangeRow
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
    public sealed class RecentTurnsRow
    {
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
        /// <summary>Gets the reply.</summary>
        public string Reply { get; init; } = null!;
    }

    /// <summary>Projects relationship history data from dialogue turns.</summary>
    public sealed class RelationshipHistoryRow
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
    public sealed class LinkTurnsRow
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
    public sealed class SuggestCorrectionRow
    {
        /// <summary>Gets the sequence number.</summary>
        public long Seq { get; init; }
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
    }

    /// <summary>Projects index dialogue links data from dialogue turns.</summary>
    public sealed class IndexDialogueLinksRow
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

    /// <summary>Returns activate dialogue for dialogue turns.</summary>
    public abstract List<ActivateDialogueRow> ActivateDialogue(
        string thread,
        string? route,
        long seq);
    /// <summary>Returns dialogue seeds seq for dialogue turns.</summary>
    public abstract List<ExchangeRow> DialogueSeedsSeq(
        string thread,
        string? route,
        string eventArg);
    /// <summary>Returns following turn for dialogue turns.</summary>
    public abstract List<ExchangeRow> FollowingTurn(
        string thread,
        string? route,
        long after);
    /// <summary>Returns index dialogue links for dialogue turns.</summary>
    public abstract List<IndexDialogueLinksRow> IndexDialogueLinks(long after);
    /// <summary>Returns link turns for dialogue turns.</summary>
    public abstract List<LinkTurnsRow> LinkTurns(
        string thread,
        string? route,
        long seq,
        int limit,
        long? relatedSeq);
    /// <summary>Returns neighbours for dialogue turns.</summary>
    public abstract List<ExchangeRow> Neighbours(string thread, string? route, long seq);
    /// <summary>Reads dialogue turns data for relationship history.</summary>
    public abstract long? ReadRelationshipHistory(string thread, string? route, string id);
    /// <summary>Reads dialogue turns data for review relationship.</summary>
    public abstract long? ReadReviewRelationship(string origin);
    /// <summary>Returns recent turns for dialogue turns.</summary>
    public abstract IEnumerable<RecentTurnsRow> RecentTurns(
        string conversationId,
        string? route,
        int limit);
    /// <summary>Returns relationship history for dialogue turns.</summary>
    public abstract List<RelationshipHistoryRow> RelationshipHistory(
        string newer,
        string older);
    /// <summary>Returns suggest correction for dialogue turns.</summary>
    public abstract List<SuggestCorrectionRow> SuggestCorrection(
        string thread,
        string? route,
        long seq);
    /// <summary>Inserts dialogue turns data for record dialogue.</summary>
    public abstract int InsertRecordDialogue(string eventId, string thread);
    /// <summary>Projects extract block data from dialogue turns.</summary>
    public sealed class ExtractBlockRow
    {
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
        /// <summary>Gets the reply.</summary>
        public string Reply { get; init; } = null!;
    }

    /// <summary>Returns extract block for dialogue turns.</summary>
    public abstract List<ExtractBlockRow> ExtractBlock(
        string thread,
        string? route,
        long start,
        long nextPosition,
        long middle,
        long end);
    /// <summary>Reads dialogue turns data for blocks.</summary>
    public abstract object? ReadBlocks(string thread, string? route);
    /// <summary>Reads dialogue turns data for closed block.</summary>
    public abstract long? ReadClosedBlock(string origin, int blockSize);
}
