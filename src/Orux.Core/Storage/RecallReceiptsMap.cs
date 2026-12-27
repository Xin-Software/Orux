namespace Orux.Core.Storage;

/// <summary>Defines storage operations for recall receipts.</summary>
public abstract class RecallReceiptsMap
{
    /// <summary>Projects direct usage data from recall receipts.</summary>
    public sealed class DirectUsageRow
    {
        /// <summary>Gets the record identifier.</summary>
        public long Id { get; init; }
        /// <summary>Gets the visit.</summary>
        public string Visit { get; init; } = null!;
        /// <summary>Gets the sources.</summary>
        public string Sources { get; init; } = null!;
        /// <summary>Gets the requests.</summary>
        public string Requests { get; init; } = null!;
        /// <summary>Gets the ambiguous requests.</summary>
        public string AmbiguousRequests { get; init; } = null!;
    }

    /// <summary>Returns direct usage for recall receipts.</summary>
    public abstract List<DirectUsageRow> DirectUsage(string run);
    /// <summary>Reads recall receipts data for trace recall.</summary>
    public abstract long? ReadTraceRecall(string root);
    /// <summary>Inserts recall receipts data for record recall.</summary>
    public abstract int InsertRecordRecall(
        string root,
        string? run,
        string? visit,
        string digest,
        string sources);
}
