namespace Orux.Persistence.Sqlite;

[LedgerTable("LocalIntents")]
internal sealed partial class SqliteDispatchStore
{
    public string? ReadLocalUncertain(string run) =>
        db.Scalar<string>(
            """
            SELECT run FROM local_intents WHERE run=@run AND done=0 UNION ALL SELECT run FROM
                local_calls WHERE run=@run AND done=0 AND (intent=1 OR id IN (SELECT call FROM
                tool_approvals WHERE call IS NOT NULL))
            """,
            new { run });

    public bool HasUncertainIntent(string run) =>
        db.Scalar<long?>(
            "SELECT 1 FROM local_intents WHERE run=@run AND done=0",
            new { run }) != null;
}
