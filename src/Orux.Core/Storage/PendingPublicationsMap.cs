namespace Orux.Core.Storage;

internal abstract class PendingPublicationsMap
{
    internal sealed class CompletePublicationRow
    {
        internal long Revision { get; init; }
        internal string Design { get; init; } = null!;
    }

    internal abstract List<CompletePublicationRow> CompletePublication(
        string fileId,
        string version);
    internal abstract int DeleteClearPublication(string id);
    internal abstract int DeleteDiscardUnpublished();
    internal abstract int InsertStagePublication(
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
