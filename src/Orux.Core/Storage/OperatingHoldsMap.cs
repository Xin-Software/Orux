namespace Orux.Core.Storage;

internal abstract class OperatingHoldsMap
{
    internal abstract long? ReadClaim();
    internal abstract object? ReadHeldWork();
    internal abstract int InsertQueueObjective(string root);
    internal abstract int InsertReleaseExecution(string root);
    internal abstract int UpdateReleaseExecution(string runId, string released);
}
