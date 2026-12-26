namespace Orux.Persistence.Sqlite;

internal sealed class WorkflowClockMap(SqliteWriteContext db)
{
    internal object? LastRevision() =>
        db.Scalar("SELECT last_insert_rowid()");

    internal int TrimClock(long revision) =>
        db.Execute("DELETE FROM workflow_clock WHERE tick<@revision", new { revision });

    internal int InsertDraft() =>
        db.Execute("INSERT INTO workflow_clock DEFAULT VALUES");
}
