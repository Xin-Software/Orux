namespace Orux.Core.Storage;

/// <summary>Defines storage operations for document edges.</summary>
public abstract class DocumentEdgesMap
{
    /// <summary>Projects scope links data from document edges.</summary>
    public sealed class ScopeLinksRow
    {
        /// <summary>Gets the kind.</summary>
        public string Kind { get; init; } = null!;
        /// <summary>Gets the dst.</summary>
        public string Dst { get; init; } = null!;
    }

    /// <summary>Returns document neighbours for document edges.</summary>
    public abstract List<string> DocumentNeighbours(string seedId, long revision);
    /// <summary>Returns scope links for document edges.</summary>
    public abstract List<ScopeLinksRow> ScopeLinks(string docId, long revision);
}
