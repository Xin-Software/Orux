namespace Orux.Persistence.Sqlite;

internal sealed class ReferenceCitationsMap(SqliteWriteContext db)
{
    internal int InsertCite(string resultId, long revision, string citations) =>
        db.Execute(
            """
            INSERT INTO reference_citations(id, revision, citations) VALUES(@resultId,@revision,
                @citations)
            """,
            new { resultId, revision, citations });
}
