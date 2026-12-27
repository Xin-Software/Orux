namespace Orux.Core.Storage;

/// <summary>Defines storage operations for pending publications.</summary>
public abstract class PendingPublicationsMap
{
    /// <summary>Projects complete publication data from pending publications.</summary>
    public sealed class CompletePublicationRow
    {
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the design.</summary>
        public string Design { get; init; } = null!;
    }

    /// <summary>Returns complete publication for pending publications.</summary>
    public abstract List<CompletePublicationRow> CompletePublication(
        string fileId,
        string version);
    /// <summary>Deletes pending publications data for clear publication.</summary>
    public abstract int DeleteClearPublication(string id);
    /// <summary>Deletes pending publications data for discard unpublished.</summary>
    public abstract int DeleteDiscardUnpublished();
    /// <summary>Inserts pending publications data for stage publication.</summary>
    public abstract int InsertStagePublication(
        string fileId,
        string version,
        string previous,
        long revision,
        string design,
        string author,
        string rationale,
        string evidence,
        string created);
}
