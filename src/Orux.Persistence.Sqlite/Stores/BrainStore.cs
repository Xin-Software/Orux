namespace Orux.Persistence.Sqlite;

internal sealed class BrainStore(SqliteWriteContext db)
{
    internal BrainInstallMap BrainInstall { get; } = new(db);
    internal BrainConfigMap BrainConfig { get; } = new(db);
    internal BrainSessionsMap BrainSessions { get; } = new(db);
    internal BrainPermitsMap BrainPermits { get; } = new(db);
    internal BrainInboxMap BrainInbox { get; } = new(db);
    internal BrainDecisionsMap BrainDecisions { get; } = new(db);
    internal BrainOriginsMap BrainOrigins { get; } = new(db);
}
