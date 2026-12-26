namespace Orux.Core.Storage;

internal abstract class ExchangeLinksMap
{
    internal sealed class ExchangeEdgesRow
    {
        internal string Source { get; init; } = null!;
        internal string Kind { get; init; } = null!;
        internal string Target { get; init; } = null!;
        internal string Origin { get; init; } = null!;
    }

    internal sealed class PairLinksRow
    {
        internal string Kind { get; init; } = null!;
        internal string Origin { get; init; } = null!;
    }

    internal abstract List<ExchangeEdgesRow> ExchangeEdges(string events);
    internal abstract List<PairLinksRow> PairLinks(long seq, long olderSeq);
    internal abstract long? ReadChangeLink(long a, long b);
    internal abstract int InsertAssociate(string newer, string older, string kind, bool active);
    internal abstract int InsertChangeLink(long newer, long older, string kind);
    internal abstract int InsertSuggestCorrection(long newer, long older);
    internal abstract int UpdateChangeLink(long a, long b);
}
