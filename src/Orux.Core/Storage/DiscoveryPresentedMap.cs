namespace Orux.Core.Storage;

/// <summary>Defines storage operations for discovery presented.</summary>
public abstract class DiscoveryPresentedMap
{
    /// <summary>Inserts discovery presented data for discovery signals.</summary>
    public abstract int InsertDiscoverySignals(string? run, string item);
}
