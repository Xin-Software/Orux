namespace Orux.Persistence.Sqlite;

internal sealed class SqliteWorkflowClockMap(SqliteWriteContext db) : WorkflowClockMap
{
    internal override object? LastRevision() =>
        db.Scalar("SELECT last_insert_rowid()");

    internal override int TrimClock(long revision) =>
        db.Execute("DELETE FROM workflow_clock WHERE tick<@revision", new { revision });

    internal override int InsertDraft() =>
        db.Execute("INSERT INTO workflow_clock DEFAULT VALUES");
}
