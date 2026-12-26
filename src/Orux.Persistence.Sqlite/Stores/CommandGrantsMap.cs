namespace Orux.Persistence.Sqlite;

internal sealed class SqliteCommandGrantsMap(SqliteWriteContext db) : CommandGrantsMap
{
    internal override int InsertBindCommand(
        string grantId,
        string workflow,
        string environment,
        string revision) =>
        db.Execute(
            """
            INSERT INTO command_grants(grant_id, workflow, environment, revision)
                VALUES(@grantId,@workflow,@environment,@revision)
            """,
            new { grantId, workflow, environment, revision });
}
