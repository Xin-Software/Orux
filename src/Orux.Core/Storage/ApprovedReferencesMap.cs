namespace Orux.Core.Storage;

/// <summary>Defines storage operations for approved references.</summary>
public abstract class ApprovedReferencesMap
{
    /// <summary>Projects research sources data from approved references.</summary>
    public sealed class ResearchSourcesRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the version.</summary>
        public int Version { get; init; }
        /// <summary>Gets the retrieved.</summary>
        public string Retrieved { get; init; } = null!;
    }

    /// <summary>Projects explore data from approved references.</summary>
    public sealed class ExploreRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the version.</summary>
        public int Version { get; init; }
        /// <summary>Gets the excerpt.</summary>
        public string Excerpt { get; init; } = null!;
        /// <summary>Indicates whether truncated applies.</summary>
        public bool Truncated { get; init; }
    }

    /// <summary>Projects references data from approved references.</summary>
    public sealed class ReferencesRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
    }

    /// <summary>Returns count for approved references.</summary>
    public abstract long Count();
    /// <summary>Returns explore for approved references.</summary>
    public abstract List<ExploreRow> Explore(
        string terms,
        int offset,
        string marker);
    /// <summary>Reads approved references data for research.</summary>
    public abstract long? ReadResearch();
    /// <summary>Returns references for approved references.</summary>
    public abstract List<ReferencesRow> References();
    /// <summary>Returns research sources for approved references.</summary>
    public abstract List<ResearchSourcesRow> ResearchSources(
        string run,
        string root);
    /// <summary>Deletes approved references data for approve reference.</summary>
    public abstract int DeleteApproveReference(string id, long revision);
    /// <summary>Deletes approved references data for check collection size.</summary>
    public abstract int DeleteCheckCollectionSize();
    /// <summary>Inserts approved references data for approve reference.</summary>
    public abstract int InsertApproveReference(string id, long revision);
}
