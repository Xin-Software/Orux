namespace Orux.Persistence.Sqlite;

internal sealed class SqliteLocalIntentsMap(SqliteWriteContext db) : LocalIntentsMap
{
    internal override object? ReadLocalUncertain(string run) =>
        db.Scalar(
            """
            SELECT run FROM local_intents WHERE run=@run AND done=0 UNION ALL SELECT run FROM
                local_calls WHERE run=@run AND done=0 AND (intent=1 OR id IN (SELECT call FROM
                tool_approvals WHERE call IS NOT NULL))
            """,
            new { run });

    internal override long? ReadOperationUncertain(string run) =>
        db.Scalar<long?>("SELECT 1 FROM local_intents WHERE run=@run AND done=0", new { run });
}
