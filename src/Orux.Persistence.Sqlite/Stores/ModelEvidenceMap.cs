namespace Orux.Persistence.Sqlite;

[LedgerTable("ModelEvidence")]
internal sealed partial class SqliteUsageStore
{
    public List<ModelEvidenceProjection> ModelEvidence(
        string attempt,
        string direction) =>
        db.Query<ModelEvidenceProjection>(
            """
            SELECT availability,parts FROM model_evidence WHERE attempt=@attempt AND
                direction=@direction
            """,
            new { attempt, direction });

    public int InsertCaptureModelEvidence(
        string attempt,
        string direction,
        string availability,
        string? body) =>
        db.Execute(
            """
            INSERT INTO model_evidence(attempt, direction, availability, parts) VALUES(@attempt,
                @direction,@availability,@body) ON CONFLICT(attempt,direction) DO NOTHING
            """,
            new { attempt, direction, availability, body });

    public int UpdateExpireEvidence(string run) =>
        db.Execute(
            """
            UPDATE model_evidence SET availability='expired',parts=NULL WHERE attempt IN
                (SELECT id FROM attempts WHERE run=@run)
            """,
            new { run });
}
