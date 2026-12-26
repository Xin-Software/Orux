using System.Security.Cryptography;
using System.Text;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private const int SharedEvidenceBytes = 1024;

    private void InitializeEvidencePayloads(int schema)
    {
        if (schema == SupportedSchema && writer.Scalar(
            "SELECT 1 FROM sqlite_schema WHERE name='evidence_candidates'"
        ) != null)
            return;
        writer.Write(
            () =>
            {
                writer.Exec(
                    """
                    CREATE TABLE IF NOT EXISTS evidence_payloads(
                        id INTEGER PRIMARY KEY,run TEXT NOT NULL REFERENCES runs(id),
                        digest BLOB NOT NULL,body TEXT NOT NULL
                    );
                    CREATE INDEX IF NOT EXISTS evidence_lookup ON evidence_payloads(run,digest);
                    """
                );
                if (writer.Scalar(
                    "SELECT 1 FROM pragma_table_info('occurrence_evidence') WHERE name='payload_id'"
                ) == null)
                    writer.Exec(
                        "ALTER TABLE occurrence_evidence ADD COLUMN payload_id INTEGER " +
                        "REFERENCES evidence_payloads(id)"
                    );
                if (writer.Scalar(
                    "SELECT 1 FROM pragma_table_info('occurrence_evidence') WHERE name='inline_key'"
                ) == null)
                    writer.Exec("ALTER TABLE occurrence_evidence ADD COLUMN inline_key TEXT");
                return writer.Exec(
                    $"""
                    CREATE INDEX IF NOT EXISTS evidence_candidates
                        ON occurrence_evidence(inline_key) WHERE inline_key IS NOT NULL;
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
                    """
                );
            }
        );
    }

    // Only captured, redacted bodies enter this lookup. Verify the exact text before sharing.
    private (long? Payload, string? InlineKey) EvidencePayload(
        string visit,
        string direction,
        string port,
        string? body
    )
    {
        if (body == null || Encoding.UTF8.GetByteCount(body) < SharedEvidenceBytes)
            return (null, null);
        string run = writer.Scalar(
            "SELECT run FROM activity_occurrences WHERE visit=$0",
            visit
        ) as string ?? throw new InvalidDataException("Unknown evidence visit.");
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(body));
        if (writer.Scalar(
            "SELECT id FROM evidence_payloads WHERE run=$0 AND digest=$1 AND body=$2",
            run,
            digest,
            body
        ) is long id)
            return (id, null);

        string key = run + ":" + Convert.ToHexString(digest);
        if (writer.Scalar(
            """
            SELECT e.rowid FROM occurrence_evidence e
            JOIN activity_occurrences a ON a.visit=e.visit
            WHERE e.inline_key=$0 AND a.run=$1 AND e.value=$2
                AND (e.visit,e.direction,e.port)<>($3,$4,$5)
            LIMIT 1
            """,
            key,
            run,
            body,
            visit,
            direction,
            port
        ) is not long first)
            return (null, key);

        // The first reference and the new one move together in the caller's transaction.
        long payload = (long)writer.Scalar(
            "INSERT INTO evidence_payloads(run,digest,body) VALUES($0,$1,$2) RETURNING id",
            run,
            digest,
            body
        )!;
        writer.Exec(
            """
            UPDATE occurrence_evidence SET value=NULL,inline_key=NULL,payload_id=$0 WHERE rowid=$1
            """,
            payload,
            first
        );
        return (payload, null);
    }
}
