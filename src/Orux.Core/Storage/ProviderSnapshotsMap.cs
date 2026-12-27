namespace Orux.Core.Storage;

/// <summary>Defines storage operations for provider snapshots.</summary>
public abstract class ProviderSnapshotsMap
{
    /// <summary>Checks for matching run records in provider snapshots.</summary>
    public abstract long? HasRun(string run);
    /// <summary>Inserts provider snapshots data for save provider snapshot.</summary>
    public abstract int InsertSaveProviderSnapshot(string run);
}
