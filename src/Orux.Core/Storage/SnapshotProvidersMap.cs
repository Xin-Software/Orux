namespace Orux.Core.Storage;

/// <summary>Defines storage operations for snapshot providers.</summary>
public abstract class SnapshotProvidersMap
{
    /// <summary>Projects provider snapshot current data from snapshot providers.</summary>
    public sealed class ProviderSnapshotCurrentRow
    {
        /// <summary>Gets the provider.</summary>
        public string Provider { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public string Revision { get; init; } = null!;
    }

    /// <summary>Returns provider snapshot current for snapshot providers.</summary>
    public abstract List<ProviderSnapshotCurrentRow> ProviderSnapshotCurrent(
        string run);
    /// <summary>Reads snapshot providers data for snapshot permits.</summary>
    public abstract object? ReadSnapshotPermits(string run, string provider);
    /// <summary>Deletes snapshot providers data for inherit provider snapshot.</summary>
    public abstract int DeleteInheritProviderSnapshot(string child);
    /// <summary>Inserts snapshot providers data for inherit provider snapshot.</summary>
    public abstract int InsertInheritProviderSnapshot(string run, string parent);
    /// <summary>Inserts snapshot providers data for save provider snapshot.</summary>
    public abstract int InsertSaveProviderSnapshot(string run, string provider, string revision);
}
