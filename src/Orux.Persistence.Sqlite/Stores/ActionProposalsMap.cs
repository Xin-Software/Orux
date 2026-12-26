namespace Orux.Persistence.Sqlite;

internal sealed class ActionProposalsMap(SqliteWriteContext db)
{
    internal int InsertRecordProposals(string attempt, string tools, int callsLength) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO action_proposals(attempt, tools, count) VALUES(@attempt,
                @tools,@callsLength)
            """,
            new { attempt, tools, callsLength });
}
