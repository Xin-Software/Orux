namespace Orux.Core.Storage;

/// <summary>Defines storage operations for exchange links.</summary>
public abstract class ExchangeLinksMap
{
    /// <summary>Projects exchange edges data from exchange links.</summary>
    public sealed class ExchangeEdgesRow
    {
        /// <summary>Gets the source.</summary>
        public string Source { get; init; } = null!;
        /// <summary>Gets the kind.</summary>
        public string Kind { get; init; } = null!;
        /// <summary>Gets the target.</summary>
        public string Target { get; init; } = null!;
        /// <summary>Gets the origin.</summary>
        public string Origin { get; init; } = null!;
    }

    /// <summary>Projects pair links data from exchange links.</summary>
    public sealed class PairLinksRow
    {
        /// <summary>Gets the kind.</summary>
        public string Kind { get; init; } = null!;
        /// <summary>Gets the origin.</summary>
        public string Origin { get; init; } = null!;
    }

    /// <summary>Returns exchange edges for exchange links.</summary>
    public abstract List<ExchangeEdgesRow> ExchangeEdges(string events);
    /// <summary>Returns pair links for exchange links.</summary>
    public abstract List<PairLinksRow> PairLinks(long seq, long olderSeq);
    /// <summary>Reads exchange links data for change link.</summary>
    public abstract long? ReadChangeLink(long a, long b);
    /// <summary>Inserts exchange links data for associate.</summary>
    public abstract int InsertAssociate(string newer, string older, string kind, bool active);
    /// <summary>Inserts exchange links data for change link.</summary>
    public abstract int InsertChangeLink(long newer, long older, string kind);
    /// <summary>Inserts exchange links data for suggest correction.</summary>
    public abstract int InsertSuggestCorrection(long newer, long older);
    /// <summary>Updates exchange links data for change link.</summary>
    public abstract int UpdateChangeLink(long a, long b);
}
