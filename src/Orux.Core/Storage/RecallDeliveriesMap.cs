namespace Orux.Core.Storage;

internal abstract class RecallDeliveriesMap
{
    internal abstract int InsertTraceRecall(
        string attempt,
        string root,
        string digest,
        string origin);
}
