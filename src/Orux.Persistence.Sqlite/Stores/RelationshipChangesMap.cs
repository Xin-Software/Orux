namespace Orux.Persistence.Sqlite;

internal sealed class SqliteRelationshipChangesMap(SqliteWriteContext db) : RelationshipChangesMap
{
    internal override object? CountItem(string item) =>
        db.Scalar("SELECT count(*) FROM relationship_changes WHERE item=@item", new { item });

    internal override int InsertChangeLink(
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
