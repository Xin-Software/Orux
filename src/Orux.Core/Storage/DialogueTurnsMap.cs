namespace Orux.Core.Storage;

internal abstract class DialogueTurnsMap
{
    internal sealed class ActivateDialogueRow
    {
        internal long Seq { get; init; }
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal bool Linked { get; init; }
    }

    internal sealed class ExchangeRow
    {
        internal long Seq { get; init; }
        internal string Event { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal string Reply { get; init; } = null!;
        internal bool Match { get; init; }
        internal string Kind { get; init; } = null!;
        internal string Origin { get; init; } = null!;
    }

    internal sealed class RecentTurnsRow
    {
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal string Reply { get; init; } = null!;
    }

    internal sealed class RelationshipHistoryRow
    {
        internal string? Route { get; init; }
        internal long Seq { get; init; }
        internal long RelatedSeq { get; init; }
        internal string Thread { get; init; } = null!;
    }

    internal sealed class LinkTurnsRow
    {
        internal string? Reply { get; init; }
        internal long Seq { get; init; }
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
    }

    internal sealed class SuggestCorrectionRow
    {
        internal long Seq { get; init; }
        internal string Message { get; init; } = null!;
    }

    internal sealed class IndexDialogueLinksRow
    {
        internal string? Route { get; init; }
        internal long Seq { get; init; }
        internal string Thread { get; init; } = null!;
        internal string Message { get; init; } = null!;
    }

    internal abstract List<ActivateDialogueRow> ActivateDialogue(
        string thread,
        string? route,
        long seq);
    internal abstract List<ExchangeRow> DialogueSeedsSeq(
        string thread,
        string? route,
        string eventArg);
    internal abstract List<ExchangeRow> FollowingTurn(
        string thread,
        string? route,
        long after);
    internal abstract List<IndexDialogueLinksRow> IndexDialogueLinks(long after);
    internal abstract List<LinkTurnsRow> LinkTurns(
        string thread,
        string? route,
        long seq,
        int limit,
        long? relatedSeq);
    internal abstract List<ExchangeRow> Neighbours(string thread, string? route, long seq);
    internal abstract long? ReadRelationshipHistory(string thread, string? route, string id);
    internal abstract long? ReadReviewRelationship(string origin);
    internal abstract IEnumerable<RecentTurnsRow> RecentTurns(
        string conversationId,
        string? route,
        int limit);
    internal abstract List<RelationshipHistoryRow> RelationshipHistory(
        string newer,
        string older);
    internal abstract List<SuggestCorrectionRow> SuggestCorrection(
        string thread,
        string? route,
        long seq);
    internal abstract int InsertRecordDialogue(string eventId, string thread);
    internal sealed class ExtractBlockRow
    {
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal string Reply { get; init; } = null!;
    }

    internal abstract List<ExtractBlockRow> ExtractBlock(
        string thread,
        string? route,
        long start,
        long nextPosition,
        long middle,
        long end);
    internal abstract object? ReadBlocks(string thread, string? route);
    internal abstract long? ReadClosedBlock(string origin, int blockSize);
}
