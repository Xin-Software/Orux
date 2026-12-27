namespace Orux.Persistence.Sqlite;

[LedgerTable("ProcedureDecisions")]
internal sealed partial class SqliteWorkflowStore
{
    public List<CommitProcedureProjection> CommitProcedure(
        string fileId,
        string version) =>
        db.Query<CommitProcedureProjection>(
            """
            SELECT run,decision FROM procedure_decisions
            WHERE workflow=@fileId AND version=@version AND decision IS NOT NULL
            """,
            new { fileId, version });

    public string? GetFingerprintByRun(string run) =>
        db.Scalar<string>(
            "SELECT fingerprint FROM procedure_decisions WHERE run=@run",
            new { run });

    public bool IsProcedureCommitted(string run) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM procedure_decisions WHERE run=@run AND decision IS NULL
            """,
            new { run }) != null;

    public bool IsPublishingProcedure(string run) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM procedure_decisions
            WHERE run=@run AND version IS NOT NULL AND decision IS NOT NULL
            """,
            new { run }) != null;

    public string? StageProcedure(
        string run,
        string fileId,
        string grant,
        string version) =>
        db.Scalar<string>(
            """
            UPDATE procedure_decisions SET version=@version
            WHERE run=@run AND workflow=@fileId AND grant_id=@grant AND version IS NULL
            RETURNING decision
            """,
            new { run, fileId, grant, version });

    public bool PrepareProcedure(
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
            new { run, workflow, grantId, fingerprint, decision }) == 1;

    public void CommitDecision(string run) =>
        db.Execute("UPDATE procedure_decisions SET decision=NULL WHERE run=@run", new { run });
}
