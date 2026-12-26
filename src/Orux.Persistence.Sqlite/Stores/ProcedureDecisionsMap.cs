namespace Orux.Persistence.Sqlite;

internal sealed class ProcedureDecisionsMap(SqliteWriteContext db)
{
    internal sealed class CommitProcedureRow
    {
        internal string Run { get; init; } = null!;
        internal string Decision { get; init; } = null!;
    }

    internal List<CommitProcedureRow> CommitProcedure(
        string fileId,
        string version) =>
        db.Query<CommitProcedureRow>(
            """
            SELECT run,decision FROM procedure_decisions
            WHERE workflow=@fileId AND version=@version AND decision IS NOT NULL
            """,
            new { fileId, version });

    internal object? GetFingerprintByRun(string run) =>
        db.Scalar("SELECT fingerprint FROM procedure_decisions WHERE run=@run", new { run });

    internal long? ReadProcedureCommitted(string run) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM procedure_decisions WHERE run=@run AND decision IS NULL
            """,
            new { run });

    internal long? ReadPublishingProcedure(string run) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM procedure_decisions
            WHERE run=@run AND version IS NOT NULL AND decision IS NOT NULL
            """,
            new { run });

    internal object? ReadStageProcedure(string run, string fileId, string grant, string version) =>
        db.Scalar(
            """
            UPDATE procedure_decisions SET version=@version
            WHERE run=@run AND workflow=@fileId AND grant_id=@grant AND version IS NULL
            RETURNING decision
            """,
            new { run, fileId, grant, version });

    internal int InsertPrepareProcedure(
        string run,
        string workflow,
        string grantId,
        string fingerprint,
        string decision) =>
        db.Execute(
            """
            INSERT INTO procedure_decisions(run,workflow,grant_id,fingerprint,decision)
            VALUES(@run,@workflow,@grantId,@fingerprint,@decision) ON CONFLICT(run) DO UPDATE
                SET decision=@decision
            WHERE version IS NULL AND fingerprint=@fingerprint AND grant_id=@grantId AND
                workflow=@workflow
            """,
            new { run, workflow, grantId, fingerprint, decision });

    internal int UpdateCommitProcedure(string run) =>
        db.Execute("UPDATE procedure_decisions SET decision=NULL WHERE run=@run", new { run });
}
