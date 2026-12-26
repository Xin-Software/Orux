namespace Orux.Persistence.Sqlite;

internal sealed class CommandGrantsMap(SqliteWriteContext db)
{
    internal int InsertBindCommand(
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
