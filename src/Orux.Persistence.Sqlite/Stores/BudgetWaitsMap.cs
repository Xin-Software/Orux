namespace Orux.Persistence.Sqlite;

[LedgerTable("BudgetWaits")]
internal sealed partial class SqliteUsageStore
{
    public int InsertAwaitAllowance(string run, string eventArg, long reset) =>
        db.Execute(
            """
            INSERT INTO budget_waits(run, event, reset) VALUES(@run,@eventArg,@reset)
            """,
            new { run, eventArg, reset });
}
