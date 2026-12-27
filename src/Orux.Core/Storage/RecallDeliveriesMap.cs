namespace Orux.Core.Storage;

/// <summary>Defines storage operations for recall deliveries.</summary>
public abstract class RecallDeliveriesMap
{
    /// <summary>Inserts recall deliveries data for trace recall.</summary>
    public abstract int InsertTraceRecall(
        string attempt,
        string root,
        string digest,
        string origin);
}
