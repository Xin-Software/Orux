namespace Orux.Core.Storage;

internal abstract class OperatorMemoriesMap
{
    internal sealed class SearchMemoriesRow
    {
        internal string? Session { get; init; }
        internal string Run { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Content { get; init; } = null!;
        internal string Created { get; init; } = null!;
    }

    internal abstract long GetIdByRun(string run);
    internal abstract long? FindVisibleId(string owner, string run, long expectedRevision);
    internal abstract List<SearchMemoriesRow> SearchMemories(
        string owner,
        string? run,
        long offset,
        bool recent,
        string phrase,
        int limit);
    internal abstract int Insert(string run);
    internal abstract int MarkForgotten(long id);
    internal abstract int AdvanceRevision(string run, long expectedRevision);
}
