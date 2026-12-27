namespace Orux.Persistence.Sqlite;

[LedgerTable("EvidencePayloads")]
internal sealed partial class SqliteExecutionStore
{
    public object? ReadEvidencePayload(string run, byte[] digest, string body) =>
        db.Scalar(
            """
            INSERT INTO evidence_payloads(run,digest,body) VALUES(@run,@digest,@body) RETURNING
                id
            """,
            new { run, digest, body });

    public object? ReadEvidencePayloadId(string run, byte[] digest, string body) =>
        db.Scalar(
            """
            SELECT id FROM evidence_payloads WHERE run=@run AND digest=@digest AND body=@body
            """,
            new { run, digest, body });
}
