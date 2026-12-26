namespace Orux.Core.Storage;

internal abstract class OpportunityCuesMap
{
    internal sealed class OpportunitiesRow
    {
        internal string? Reply { get; init; }
        internal string? Focus { get; init; }
        internal string Origin { get; init; } = null!;
        internal string Reason { get; init; } = null!;
    }

    internal abstract List<OpportunitiesRow> Opportunities();
    internal abstract int InsertRecordOpportunity(string origin);
    internal abstract int InsertRecordOpportunityOrigin(string origin);
    internal abstract int InsertRecordReviewCue(string origin, string reason);
    internal abstract int UpdateOpportunities(string? runId, string origin);
    internal abstract int UpdateRecordOpportunity(string eventId);
}
