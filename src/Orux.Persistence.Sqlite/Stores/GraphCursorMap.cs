namespace Orux.Persistence.Sqlite;

internal sealed class GraphCursorMap(SqliteWriteContext db)
{
    internal object? ReadIndexDialogueLinks() =>
        db.Scalar("SELECT seq FROM graph_cursor WHERE id=1");

    internal int UpdateIndexDialogueLinks(long after) =>
        db.Execute("UPDATE graph_cursor SET seq=@after WHERE id=1", new { after });
}
