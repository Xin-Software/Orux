namespace Orux.Persistence.Sqlite;

[LedgerTable("GraphCursor")]
internal sealed partial class SqliteRelationshipStore
{
    public object? ReadIndexDialogueLinks() =>
        db.Scalar("SELECT seq FROM graph_cursor WHERE id=1");

    public int UpdateIndexDialogueLinks(long after) =>
        db.Execute("UPDATE graph_cursor SET seq=@after WHERE id=1", new { after });
}
