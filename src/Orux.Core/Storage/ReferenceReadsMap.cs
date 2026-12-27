namespace Orux.Core.Storage;

/// <summary>Defines storage operations for reference reads.</summary>
public abstract class ReferenceReadsMap
{
    /// <summary>Projects citation data from reference reads.</summary>
    public sealed class CitationRow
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

    /// <summary>Counts run.</summary>
    public abstract object? CountRun(string run);
    /// <summary>Reads reference reads data for citation.</summary>
    public abstract List<CitationRow> ReadCitation(string root, string reference);
    /// <summary>Inserts reference reads data for register read.</summary>
    public abstract int InsertRegisterRead(
        string run,
        string root,
        string sourceId,
        long revision,
        string retrieved);
    /// <summary>Updates reference reads data for research.</summary>
    public abstract int UpdateResearch(string run);
}
