namespace Orux.Persistence.Sqlite;

internal sealed class SqliteEvidencePayloadsMap(SqliteWriteContext db) : EvidencePayloadsMap
{
    internal override object? ReadEvidencePayload(string run, byte[] digest, string body) =>
        db.Scalar(
            """
            INSERT INTO evidence_payloads(run,digest,body) VALUES(@run,@digest,@body) RETURNING
                id
            """,
            new { run, digest, body });

    internal override object? ReadEvidencePayloadId(string run, byte[] digest, string body) =>
        db.Scalar(
            """
            SELECT id FROM evidence_payloads WHERE run=@run AND digest=@digest AND body=@body
            """,
            new { run, digest, body });
}
