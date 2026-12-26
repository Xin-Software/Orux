namespace Orux.Core.Storage;

internal abstract class LearningReadsMap
{
    internal abstract long? ReadRevision(string? runId, string documentId, long revision);
    internal abstract int InsertRecordLearningReads(string run, string documentId, long revision);
}
