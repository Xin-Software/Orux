namespace Orux.Core.Storage;

internal abstract class ReconciledMap
{
    internal sealed class MergeContextsRow
    {
        internal string? Error { get; init; }
        internal string Destination { get; init; } = null!;
    }

    internal abstract List<MergeContextsRow> MergeContexts(string source);
    internal abstract long? ReadPublishContext(string root);
    internal abstract int InsertMergeContexts(string source, string? error);
}
