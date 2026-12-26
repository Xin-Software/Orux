namespace Orux.Persistence.Sqlite;

internal sealed class BudgetWaitsMap(SqliteWriteContext db)
{
    internal int InsertAwaitAllowance(string run, string eventArg, long reset) =>
        db.Execute(
            """
            INSERT INTO budget_waits(run, event, reset) VALUES(@run,@eventArg,@reset)
            """,
            new { run, eventArg, reset });
}
