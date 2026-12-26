namespace Orux.Core.Storage;

internal abstract class DocumentEdgesMap
{
    internal sealed class ScopeLinksRow
    {
        internal string Kind { get; init; } = null!;
        internal string Dst { get; init; } = null!;
    }

    internal abstract List<string> DocumentNeighbours(string seedId, long revision);
    internal abstract List<ScopeLinksRow> ScopeLinks(string docId, long revision);
}
