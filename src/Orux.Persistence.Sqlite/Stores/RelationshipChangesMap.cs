namespace Orux.Persistence.Sqlite;

[LedgerTable("RelationshipChanges")]
internal sealed partial class SqliteRelationshipStore
{
    public long CountItem(string item) =>
        db.Scalar<long>("SELECT count(*) FROM relationship_changes WHERE item=@item", new { item });

    private int RecordLinkChange(
        string item,
        long newer,
        long older,
        string previous,
        string kind,
        string? run) =>
        db.Execute(
            """
            INSERT INTO relationship_changes(item, newer, older, previous, kind, run)
                VALUES(@item,@newer,@older,@previous,@kind,@run)
            """,
            new { item, newer, older, previous, kind, run });
}
