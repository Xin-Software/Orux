namespace Orux.Core.Storage;

/// <summary>Defines storage operations for learning reads.</summary>
public abstract class LearningReadsMap
{
    /// <summary>Reads learning reads data for revision.</summary>
    public abstract long? ReadRevision(string? runId, string documentId, long revision);
    /// <summary>Inserts learning reads data for record learning reads.</summary>
    public abstract int InsertRecordLearningReads(string run, string documentId, long revision);
}
