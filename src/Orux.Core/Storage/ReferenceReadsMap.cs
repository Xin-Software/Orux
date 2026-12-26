namespace Orux.Core.Storage;

internal abstract class ReferenceReadsMap
{
    internal sealed class CitationRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal int Version { get; init; }
        internal string Retrieved { get; init; } = null!;
    }

    internal abstract object? CountRun(string run);
    internal abstract List<CitationRow> ReadCitation(string root, string reference);
    internal abstract int InsertRegisterRead(
        string run,
        string root,
        string sourceId,
        long revision,
        string retrieved);
    internal abstract int UpdateResearch(string run);
}
