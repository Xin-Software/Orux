namespace Orux.Persistence.Sqlite;

[LedgerTable("LearningReads")]
internal sealed partial class SqliteDocumentStore
{
    public long? ReadRevision(string? runId, string documentId, long revision) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM learning_reads WHERE run=@runId AND id=@documentId AND
                revision=@revision
            """,
            new { runId, documentId, revision });

    public int InsertRecordLearningReads(string run, string documentId, long revision) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO learning_reads(run, id, revision) VALUES(@run,@documentId,
                @revision)
            """,
            new { run, documentId, revision });
}
