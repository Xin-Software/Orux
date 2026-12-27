namespace Orux.Core.Storage;

/// <summary>Defines storage operations for workflow drafts.</summary>
public abstract class WorkflowDraftsMap
{
    /// <summary>Projects draft data from workflow drafts.</summary>
    public sealed class DraftRow
    {
        /// <summary>Gets the basis.</summary>
        public string? Basis { get; init; }
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the design.</summary>
        public string Design { get; init; } = null!;
    }

    /// <summary>Returns draft for workflow drafts.</summary>
    public abstract List<DraftRow> Draft(string id);
    /// <summary>Returns draft identifiers for workflow drafts.</summary>
    public abstract List<string> DraftIds();
    /// <summary>Returns discard for workflow drafts.</summary>
    public abstract int Discard(string id, long revision);
    /// <summary>Inserts workflow drafts data for draft.</summary>
    public abstract int InsertDraft(string id, long revision, string? basis, string design);
}
