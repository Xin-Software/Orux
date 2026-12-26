namespace Orux.Core.Storage;

internal abstract class RecallReceiptsMap
{
    internal sealed class DirectUsageRow
    {
        internal long Id { get; init; }
        internal string Visit { get; init; } = null!;
        internal string Sources { get; init; } = null!;
        internal string Requests { get; init; } = null!;
        internal string AmbiguousRequests { get; init; } = null!;
    }

    internal abstract List<DirectUsageRow> DirectUsage(string run);
    internal abstract long? ReadTraceRecall(string root);
    internal abstract int InsertRecordRecall(
        string root,
        string? run,
        string? visit,
        string digest,
        string sources);
}
