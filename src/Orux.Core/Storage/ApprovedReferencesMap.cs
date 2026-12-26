namespace Orux.Core.Storage;

internal abstract class ApprovedReferencesMap
{
    internal sealed class ResearchSourcesRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal int Version { get; init; }
        internal string Retrieved { get; init; } = null!;
    }

    internal sealed class ExploreRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal int Version { get; init; }
        internal string Excerpt { get; init; } = null!;
        internal bool Truncated { get; init; }
    }

    internal sealed class ReferencesRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
    }

    internal abstract long Count();
    internal abstract List<ExploreRow> Explore(
        string terms,
        int offset,
        string marker);
    internal abstract long? ReadResearch();
    internal abstract List<ReferencesRow> References();
    internal abstract List<ResearchSourcesRow> ResearchSources(
        string run,
        string root);
    internal abstract int DeleteApproveReference(string id, long revision);
    internal abstract int DeleteCheckCollectionSize();
    internal abstract int InsertApproveReference(string id, long revision);
}
