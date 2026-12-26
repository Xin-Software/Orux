namespace Orux.Core.Storage;

internal abstract class SnapshotProvidersMap
{
    internal sealed class ProviderSnapshotCurrentRow
    {
        internal string Provider { get; init; } = null!;
        internal string Revision { get; init; } = null!;
    }

    internal abstract List<ProviderSnapshotCurrentRow> ProviderSnapshotCurrent(
        string run);
    internal abstract object? ReadSnapshotPermits(string run, string provider);
    internal abstract int DeleteInheritProviderSnapshot(string child);
    internal abstract int InsertInheritProviderSnapshot(string run, string parent);
    internal abstract int InsertSaveProviderSnapshot(string run, string provider, string revision);
}
