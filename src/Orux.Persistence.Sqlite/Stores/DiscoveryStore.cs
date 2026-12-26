namespace Orux.Persistence.Sqlite;

internal sealed class DiscoveryStore(SqliteWriteContext db)
{
    internal OpportunityCuesMap OpportunityCues { get; } = new(db);
    internal DiscoveryConfigMap DiscoveryConfig { get; } = new(db);
    internal DiscoveryItemsMap DiscoveryItems { get; } = new(db);
    internal DiscoveryCuesMap DiscoveryCues { get; } = new(db);
    internal DiscoveryMembersMap DiscoveryMembers { get; } = new(db);
    internal DiscoveryRunsMap DiscoveryRuns { get; } = new(db);
    internal DiscoveryPresentedMap DiscoveryPresented { get; } = new(db);
    internal DiscoverySignalsMap DiscoverySignals { get; } = new(db);
}
