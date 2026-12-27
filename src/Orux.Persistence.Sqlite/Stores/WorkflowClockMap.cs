namespace Orux.Persistence.Sqlite;

internal sealed class SqliteWorkflowClockMap(SqliteWriteContext db) : WorkflowClockMap
{
    public override object? LastRevision() =>
        db.Scalar("SELECT last_insert_rowid()");

    public override int TrimClock(long revision) =>
        db.Execute("DELETE FROM workflow_clock WHERE tick<@revision", new { revision });

    public override int InsertDraft() =>
        db.Execute("INSERT INTO workflow_clock DEFAULT VALUES");
}
