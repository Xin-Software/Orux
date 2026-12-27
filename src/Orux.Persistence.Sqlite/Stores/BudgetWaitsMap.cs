namespace Orux.Persistence.Sqlite;

internal sealed class SqliteBudgetWaitsMap(SqliteWriteContext db) : BudgetWaitsMap
{
    public override int InsertAwaitAllowance(string run, string eventArg, long reset) =>
        db.Execute(
            """
            INSERT INTO budget_waits(run, event, reset) VALUES(@run,@eventArg,@reset)
            """,
            new { run, eventArg, reset });
}
