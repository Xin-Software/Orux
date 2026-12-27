namespace Orux.Persistence.Sqlite;

[LedgerTable("ReferenceCitations")]
internal sealed partial class SqliteDocumentStore
{
    public int InsertCite(string resultId, long revision, string citations) =>
        db.Execute(
            """
            INSERT INTO reference_citations(id, revision, citations) VALUES(@resultId,@revision,
                @citations)
            """,
            new { resultId, revision, citations });
}
