namespace Orux.Core.Storage;

internal abstract class DiscoveryConfigMap
{
    internal abstract object? ReadAgentIntake();
    internal abstract object? ReadCheckDiscoveryBudget(string root);
    internal abstract object? ReadDiscoveryRevision();
    internal abstract object? ReadDiscoveryStatus();
    internal abstract object? ReadDiscoveryStatusPaused();
    internal abstract object? ReadNextDiscovery();
    internal abstract long? ReadOfferReduction();
    internal abstract object? ReadSaveDiscovery();
    internal abstract int InsertSaveDiscovery(
        string revision,
        object hourly,
        string? intake,
        int paused);
    internal abstract int UpdateAvailableSession(string revision);
    internal abstract int UpdateConfigureDiscovery(long hourly);
    internal abstract int UpdateConfigureDiscoveryHourly();
    internal abstract int UpdateConfigureDiscoveryIntake(string action);
    internal abstract int UpdateConfigureDiscoveryPaused(int paused);
    internal abstract int UpdateOfferDiscovery();
}
