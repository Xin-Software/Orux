namespace Orux.Persistence.Sqlite;

internal sealed class ModelEvidenceMap(SqliteWriteContext db)
{
    internal sealed class ModelEvidenceRow
    {
        internal string? Parts { get; init; }
        internal string Availability { get; init; } = null!;
    }

    internal List<ModelEvidenceRow> ModelEvidence(
        string attempt,
        string direction) =>
        db.Query<ModelEvidenceRow>(
            """
            SELECT availability,parts FROM model_evidence WHERE attempt=@attempt AND
                direction=@direction
            """,
            new { attempt, direction });

    internal int InsertCaptureModelEvidence(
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

    internal int UpdateExpireEvidence(string run) =>
        db.Execute(
            """
            UPDATE model_evidence SET availability='expired',parts=NULL WHERE attempt IN
                (SELECT id FROM attempts WHERE run=@run)
            """,
            new { run });
}
