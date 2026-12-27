namespace Orux.Core.Storage;

/// <summary>Defines storage operations for discovery config.</summary>
public abstract class DiscoveryConfigMap
{
    /// <summary>Reads discovery config data for agent intake.</summary>
    public abstract object? ReadAgentIntake();
    /// <summary>Reads discovery config data for check discovery budget.</summary>
    public abstract object? ReadCheckDiscoveryBudget(string root);
    /// <summary>Reads discovery config data for discovery revision.</summary>
    public abstract object? ReadDiscoveryRevision();
    /// <summary>Reads discovery config data for discovery status.</summary>
    public abstract object? ReadDiscoveryStatus();
    /// <summary>Reads discovery config data for discovery status paused.</summary>
    public abstract object? ReadDiscoveryStatusPaused();
    /// <summary>Reads discovery config data for next discovery.</summary>
    public abstract object? ReadNextDiscovery();
    /// <summary>Reads discovery config data for offer reduction.</summary>
    public abstract long? ReadOfferReduction();
    /// <summary>Reads discovery config data for save discovery.</summary>
    public abstract object? ReadSaveDiscovery();
    /// <summary>Inserts discovery config data for save discovery.</summary>
    public abstract int InsertSaveDiscovery(
        string revision,
        object hourly,
        string? intake,
        int paused);
    /// <summary>Updates discovery config data for available session.</summary>
    public abstract int UpdateAvailableSession(string revision);
    /// <summary>Updates discovery config data for configure discovery.</summary>
    public abstract int UpdateConfigureDiscovery(long hourly);
    /// <summary>Updates discovery config data for configure discovery hourly.</summary>
    public abstract int UpdateConfigureDiscoveryHourly();
    /// <summary>Updates discovery config data for configure discovery intake.</summary>
    public abstract int UpdateConfigureDiscoveryIntake(string action);
    /// <summary>Updates discovery config data for configure discovery paused.</summary>
    public abstract int UpdateConfigureDiscoveryPaused(int paused);
    /// <summary>Updates discovery config data for offer discovery.</summary>
    public abstract int UpdateOfferDiscovery();
}
