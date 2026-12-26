using System.Security.Cryptography;
using System.Text;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private const int SharedEvidenceBytes = 1024;

    private void InitializeEvidencePayloads(int schema)
    {
        if (schema == SupportedSchema && writer.Scalar(
            "SELECT 1 FROM sqlite_schema WHERE name='evidence_payloads'") != null)
            return;
        writer.Write(
            () =>
            {
                writer.Execute(
                    """
                    CREATE TABLE IF NOT EXISTS evidence_payloads(
                        id INTEGER PRIMARY KEY,run TEXT NOT NULL REFERENCES runs(id),
                        digest BLOB NOT NULL,body TEXT NOT NULL
                    );
                    CREATE INDEX IF NOT EXISTS evidence_lookup ON evidence_payloads(run,digest);
                    """);
                if (writer.Scalar(
                    "SELECT 1 FROM pragma_table_info('occurrence_evidence') " +
                    "WHERE name='payload_id'") == null)
                    writer.Execute(
                        "ALTER TABLE occurrence_evidence ADD COLUMN payload_id INTEGER " +
                        "REFERENCES evidence_payloads(id)");
                return writer.Execute(
                    $"""
                    CREATE INDEX IF NOT EXISTS evidence_references
                        ON occurrence_evidence(payload_id) WHERE payload_id IS NOT NULL;
                    CREATE TRIGGER IF NOT EXISTS evidence_replaced
                    AFTER UPDATE OF payload_id ON occurrence_evidence
                    WHEN OLD.payload_id IS NOT NULL AND OLD.payload_id IS NOT NEW.payload_id
                    BEGIN
                        DELETE FROM evidence_payloads WHERE id=OLD.payload_id AND NOT EXISTS
                            (SELECT 1 FROM occurrence_evidence WHERE payload_id=OLD.payload_id);
                    END;
                    CREATE TRIGGER IF NOT EXISTS evidence_removed
                    AFTER DELETE ON occurrence_evidence WHEN OLD.payload_id IS NOT NULL
                    BEGIN
                        DELETE FROM evidence_payloads WHERE id=OLD.payload_id AND NOT EXISTS
                            (SELECT 1 FROM occurrence_evidence WHERE payload_id=OLD.payload_id);
                    END;
                    PRAGMA user_version={SupportedSchema};
                    """);
            });
    }

    // Only captured, redacted bodies enter this lookup. The digest narrows the search.
    private long? EvidencePayload(string visit, string? body)
    {
        if (body == null || Encoding.UTF8.GetByteCount(body) < SharedEvidenceBytes)
            return null;
        string run =
            writer.Execution.ActivityOccurrences.GetRunByVisit(visit) as string
                ?? throw new InvalidDataException("Unknown evidence visit.");
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(body));
        if (writer.Execution.EvidencePayloads.ReadEvidencePayloadId(run, digest, body) is long id)
            return id;
        return (long)writer.Execution.EvidencePayloads.ReadEvidencePayload(run, digest, body)!;
    }
}
