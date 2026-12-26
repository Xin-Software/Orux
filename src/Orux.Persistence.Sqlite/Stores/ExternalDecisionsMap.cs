namespace Orux.Persistence.Sqlite;

internal sealed class SqliteExternalDecisionsMap(SqliteWriteContext db) : ExternalDecisionsMap
{

    internal override object? CountRun(string run) =>
        db.Scalar("SELECT count(*) FROM external_decisions WHERE run=@run", new { run });

    internal override List<ExternalDecisionRow> ExternalDecision(
        string run,
        string key) =>
        db.Query<ExternalDecisionRow>(
            """
            SELECT checkpoint,digest,outcome FROM external_decisions WHERE run=@run AND key=@key
            """,
            new { run, key });

    internal override int InsertExternalDecisionIntent(
        string run,
        string key,
        string checkpoint,
        string digest,
        string operation) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO external_decisions(run, key, checkpoint, digest, operation,
                outcome) SELECT id,@key,@checkpoint,@digest,@operation,'pending' FROM runs
                WHERE id=@run AND state='suspended'
            """,
            new { run, key, checkpoint, digest, operation });

    internal override int UpdateExternalDecisionOutcome(string run, string key, string outcome) =>
        db.Execute(
            """
            UPDATE external_decisions SET outcome=@outcome WHERE run=@run AND key=@key
            """,
            new { run, key, outcome });
}
