namespace Orux.Core.Storage;

/// <summary>Defines storage operations for workspace usage.</summary>
public abstract class WorkspaceUsageMap
{
    /// <summary>Inserts workspace usage data for reserve workspace write.</summary>
    public abstract int InsertReserveWorkspaceWrite(string workspace);
    /// <summary>Updates workspace usage data for reserve workspace write.</summary>
    public abstract int UpdateReserveWorkspaceWrite(string workspace, int bytes);
}
