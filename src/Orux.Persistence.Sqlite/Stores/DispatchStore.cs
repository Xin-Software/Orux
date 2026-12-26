namespace Orux.Persistence.Sqlite;

internal sealed class DispatchStore(SqliteWriteContext db)
{
    internal ExternalMap External { get; } = new(db);
    internal CallbacksMap Callbacks { get; } = new(db);
    internal LocalIntentsMap LocalIntents { get; } = new(db);
    internal ProviderSnapshotsMap ProviderSnapshots { get; } = new(db);
    internal SnapshotProvidersMap SnapshotProviders { get; } = new(db);
    internal LocalCallsMap LocalCalls { get; } = new(db);
    internal ExternalDecisionsMap ExternalDecisions { get; } = new(db);
    internal ResourceScopesMap ResourceScopes { get; } = new(db);
    internal ToolArtifactsMap ToolArtifacts { get; } = new(db);
    internal ToolApprovalsMap ToolApprovals { get; } = new(db);
    internal ProcessResultsMap ProcessResults { get; } = new(db);
}
