namespace Orux.Core.Storage;

internal abstract class DiscoveryCuesMap
{
    internal sealed class PriorOpportunitiesRow
    {
        internal string? Reply { get; init; }
        internal string? Focus { get; init; }
        internal string Origin { get; init; } = null!;
        internal string Reason { get; init; } = null!;
    }

    internal abstract List<PriorOpportunitiesRow> PriorOpportunities(string id);
    internal abstract int InsertAttachOpportunities(string item, string run);
}
