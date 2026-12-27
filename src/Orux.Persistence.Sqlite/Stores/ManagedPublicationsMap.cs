namespace Orux.Persistence.Sqlite;

[LedgerTable("ManagedPublications")]
internal sealed partial class SqliteWorkflowStore
{
    public List<ComparePublicationProjection> ComparePublication(
        string? id,
        string? version) =>
        db.Query<ComparePublicationProjection>(
            """
            SELECT previous,author,rationale,evidence,created FROM managed_publications
            WHERE id=@id AND version=@version ORDER BY rowid DESC LIMIT 1
            """,
            new { id, version });

    public int InsertCompletePublication(string fileId) =>
        db.Execute(
            """
            INSERT INTO managed_publications(id, version, previous, author, rationale, evidence,
                created) SELECT id,version,previous,author,rationale,evidence,created
            FROM pending_publications WHERE id=@fileId
            """,
            new { fileId });
}
