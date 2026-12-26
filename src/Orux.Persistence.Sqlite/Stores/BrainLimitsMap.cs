namespace Orux.Persistence.Sqlite;

internal sealed class BrainLimitsMap(SqliteWriteContext db)
{
    internal sealed class ExecutionPressureRow
    {
        internal int Calls { get; init; }
        internal int Tools { get; init; }
        internal int Activities { get; init; }
    }

    internal List<ExecutionPressureRow> ExecutionPressure(string root) =>
        db.Query<ExecutionPressureRow>(
            "SELECT calls,tools,activities FROM brain_limits WHERE run=@root",
            new { root });

    internal int InsertPinExecutionLimits(string run, int calls, int tools, int activities) =>
        db.Execute(
            """
            INSERT INTO brain_limits(run, calls, tools, activities) VALUES(@run,@calls,@tools,
                @activities)
            """,
            new { run, calls, tools, activities });
}
