namespace Orux.Persistence.Sqlite;

[LedgerTable("GraphCursor")]
internal sealed partial class SqliteRelationshipStore
{
    public long DialogueCursor() =>
        db.Scalar<long>("SELECT seq FROM graph_cursor WHERE id=1");

    public void AdvanceDialogueCursor(long after) =>
        db.Execute("UPDATE graph_cursor SET seq=@after WHERE id=1", new { after });
}
