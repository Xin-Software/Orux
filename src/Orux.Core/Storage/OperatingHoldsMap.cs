namespace Orux.Core.Storage;

/// <summary>Defines storage operations for operating holds.</summary>
public abstract class OperatingHoldsMap
{
    /// <summary>Reads operating holds data for claim.</summary>
    public abstract long? ReadClaim();
    /// <summary>Reads operating holds data for held work.</summary>
    public abstract object? ReadHeldWork();
    /// <summary>Inserts operating holds data for queue objective.</summary>
    public abstract int InsertQueueObjective(string root);
    /// <summary>Inserts operating holds data for release execution.</summary>
    public abstract int InsertReleaseExecution(string root);
    /// <summary>Updates operating holds data for release execution.</summary>
    public abstract int UpdateReleaseExecution(string runId, string released);
}
