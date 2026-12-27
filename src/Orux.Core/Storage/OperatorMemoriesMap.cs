namespace Orux.Core.Storage;

/// <summary>Defines storage operations for operator memories.</summary>
public abstract class OperatorMemoriesMap
{
    /// <summary>Projects search memories data from operator memories.</summary>
    public sealed class SearchMemoriesRow
    {
        /// <summary>Gets the session.</summary>
        public string? Session { get; init; }
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the content.</summary>
        public string Content { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
    }

    /// <summary>Gets id by run.</summary>
    public abstract long GetIdByRun(string run);
    /// <summary>Finds visible identifier.</summary>
    public abstract long? FindVisibleId(string owner, string run, long expectedRevision);
    /// <summary>Returns search memories for operator memories.</summary>
    public abstract List<SearchMemoriesRow> SearchMemories(
        string owner,
        string? run,
        long offset,
        bool recent,
        string phrase,
        int limit);
    /// <summary>Returns insert for operator memories.</summary>
    public abstract int Insert(string run);
    /// <summary>Marks forgotten.</summary>
    public abstract int MarkForgotten(long id);
    /// <summary>Returns advance revision for operator memories.</summary>
    public abstract int AdvanceRevision(string run, long expectedRevision);
}
