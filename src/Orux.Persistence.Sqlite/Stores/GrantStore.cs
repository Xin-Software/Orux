namespace Orux.Persistence.Sqlite;

internal sealed class GrantStore(SqliteWriteContext db)
{
    internal BearerGrantsMap BearerGrants { get; } = new(db);
    internal CustomBrainGrantsMap CustomBrainGrants { get; } = new(db);
    internal CommandGrantsMap CommandGrants { get; } = new(db);
    internal GrantRunsMap GrantRuns { get; } = new(db);
    internal GrantAuditMap GrantAudit { get; } = new(db);
}
