namespace Orux.Core.Storage;

internal abstract class WorkflowDraftsMap
{
    internal sealed class DraftRow
    {
        internal string? Basis { get; init; }
        internal long Revision { get; init; }
        internal string Design { get; init; } = null!;
    }

    internal abstract List<DraftRow> Draft(string id);
    internal abstract List<string> DraftIds();
    internal abstract int Discard(string id, long revision);
    internal abstract int InsertDraft(string id, long revision, string? basis, string design);
}
