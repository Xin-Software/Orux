namespace Orux.Core.Storage;

internal abstract class GrantRunsMap
{
    internal abstract object? ReadRunGrantCurrent(string run);
    internal abstract int InsertAdmitCalls(string run, string parent);
    internal abstract int InsertBindGrant(string run, string grantId);
}
