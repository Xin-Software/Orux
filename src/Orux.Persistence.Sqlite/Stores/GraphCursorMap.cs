namespace Orux.Persistence.Sqlite;

internal sealed class SqliteGraphCursorMap(SqliteWriteContext db) : GraphCursorMap
{
    public override object? ReadIndexDialogueLinks() =>
        db.Scalar("SELECT seq FROM graph_cursor WHERE id=1");

    public override int UpdateIndexDialogueLinks(long after) =>
        db.Execute("UPDATE graph_cursor SET seq=@after WHERE id=1", new { after });
}
