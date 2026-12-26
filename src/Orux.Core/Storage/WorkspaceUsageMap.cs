namespace Orux.Core.Storage;

internal abstract class WorkspaceUsageMap
{
    internal abstract int InsertReserveWorkspaceWrite(string workspace);
    internal abstract int UpdateReserveWorkspaceWrite(string workspace, int bytes);
}
