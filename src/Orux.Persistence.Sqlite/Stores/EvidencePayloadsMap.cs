namespace Orux.Persistence.Sqlite;

[LedgerTable("EvidencePayloads")]
internal sealed partial class SqliteExecutionStore
{
    private long ReadEvidencePayload(string run, byte[] digest, string body) =>
        db.Scalar<long>(
            """
            INSERT INTO evidence_payloads(run,digest,body) VALUES(@run,@digest,@body) RETURNING
                id
            """,
            new { run, digest, body });

    private long? ReadEvidencePayloadId(string run, byte[] digest, string body) =>
        db.Scalar<long?>(
            """
            SELECT id FROM evidence_payloads WHERE run=@run AND digest=@digest AND body=@body
            """,
            new { run, digest, body });

    public long StoreEvidence(string run, byte[] digest, string body) =>
        ReadEvidencePayloadId(run, digest, body) ?? ReadEvidencePayload(run, digest, body);
}
