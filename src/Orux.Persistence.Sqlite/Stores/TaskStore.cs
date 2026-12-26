namespace Orux.Persistence.Sqlite;

internal sealed class TaskStore(SqliteWriteContext db)
{
    internal TaskEventsMap TaskEvents { get; } = new(db);
    internal TaskUpdatesMap TaskUpdates { get; } = new(db);
}
