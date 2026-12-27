namespace Orux.Persistence.Sqlite;

[LedgerTable("WorkflowClock")]
internal sealed partial class SqliteWorkflowStore
{
    private object? LastRevision() =>
        db.Scalar("SELECT last_insert_rowid()");

    private int TrimClock(long revision) =>
        db.Execute("DELETE FROM workflow_clock WHERE tick<@revision", new { revision });

    private int AdvanceClock() =>
        db.Execute("INSERT INTO workflow_clock DEFAULT VALUES");
}
