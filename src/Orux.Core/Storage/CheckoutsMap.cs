namespace Orux.Core.Storage;

internal abstract class CheckoutsMap
{
    internal abstract long? HasHolder(string root);
    internal abstract List<string> InitializeCheckouts();
    internal abstract object? ReadBlockingRun(string owner, string session);
    internal abstract int InsertRequest(string resource);
    internal abstract int UpdateAcquire(string root, string request);
    internal abstract int UpdateRelease(string root);
    internal abstract int UpdateReleaseChild(string key, string root);
}
