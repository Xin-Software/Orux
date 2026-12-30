namespace Orux.Application.Learning;

internal sealed class LearningReads(
    IDocumentStore documentData)
{
    internal void RecordLearningReads(BrainReceipt item, IEnumerable<StoredDocument> documents)
    {
        if (item.RunId == null)
            return;
        foreach (StoredDocument document in documents.Where(d => d.EvidenceEvents != null))
            documentData.RecordLearningReads(
                item.RunId,
                document.Id,
                document.Revision);
    }

    internal bool ReadRevision(BrainReceipt item, StoredDocument document) =>
        documentData.HasReadRevision(
                                item.RunId,
                                document.Id,
                                document.Revision);
}
