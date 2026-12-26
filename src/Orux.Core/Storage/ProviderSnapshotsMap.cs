namespace Orux.Core.Storage;

internal abstract class ProviderSnapshotsMap
{
    internal abstract long? HasRun(string run);
    internal abstract int InsertSaveProviderSnapshot(string run);
}
