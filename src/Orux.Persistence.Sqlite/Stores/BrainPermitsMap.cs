namespace Orux.Persistence.Sqlite;

[LedgerTable("BrainPermits")]
internal sealed partial class SqliteBrainStore
{
    public List<PermitsProjection> Permits(string brain, string? version, long offset) =>
        db.Query<PermitsProjection>(
            """
            SELECT workflow,version,environment,revision,expires FROM brain_permits
            WHERE brain=@brain AND (@version IS NULL OR version=@version)
            ORDER BY workflow,version LIMIT 8 OFFSET @offset
            """,
            new { brain, version, offset });

    public int DeletePermitTask(string brain, string workflow, string version) =>
        db.Execute(
            """
            DELETE FROM brain_permits WHERE brain=@brain AND workflow=@workflow AND
                version=@version
            """,
            new { brain, workflow, version });

    public int InsertPermitTask(
        string brain,
        string workflow,
        string version,
        string? environment,
        string? revision,
        long? expires) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO brain_permits(brain, workflow, version, environment,
                revision, expires) VALUES(@brain,@workflow,@version,@environment,@revision,
                @expires)
            """,
            new { brain, workflow, version, environment, revision, expires });
}
