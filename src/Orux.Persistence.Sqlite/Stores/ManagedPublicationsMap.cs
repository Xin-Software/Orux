namespace Orux.Persistence.Sqlite;

internal sealed class SqliteManagedPublicationsMap(SqliteWriteContext db) : ManagedPublicationsMap
{

    internal override List<ComparePublicationRow> ComparePublication(
        string? id,
        string? version) =>
        db.Query<ComparePublicationRow>(
            """
            SELECT previous,author,rationale,evidence,created FROM managed_publications
            WHERE id=@id AND version=@version ORDER BY rowid DESC LIMIT 1
            """,
            new { id, version });

    internal override int InsertCompletePublication(string fileId) =>
        db.Execute(
            """
            INSERT INTO managed_publications(id, version, previous, author, rationale, evidence,
                created) SELECT id,version,previous,author,rationale,evidence,created
            FROM pending_publications WHERE id=@fileId
            """,
            new { fileId });
}
