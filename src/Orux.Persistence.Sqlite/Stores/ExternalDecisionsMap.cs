namespace Orux.Persistence.Sqlite;

[LedgerTable("ExternalDecisions")]
internal sealed partial class SqliteDispatchStore
{
    public object? CountRunExternalDecisions(string run) =>
        db.Scalar("SELECT count(*) FROM external_decisions WHERE run=@run", new { run });

    public ExternalDecision? Decision(
        string run,
        string key) =>
        db.Query<ExternalDecisionProjection>(
            """
            SELECT checkpoint,digest,outcome FROM external_decisions WHERE run=@run AND key=@key
            """,
            new { run, key }).Select(r =>
                new ExternalDecision(r.Checkpoint, r.Digest, r.Outcome)).SingleOrDefault();

    public int InsertExternalDecisionIntent(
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

    public int RecordDecisionOutcome(string run, string key, string outcome) =>
        db.Execute(
            """
            UPDATE external_decisions SET outcome=@outcome WHERE run=@run AND key=@key
            """,
            new { run, key, outcome });

    /// <summary>Projects external decision data from external decisions.</summary>
    private sealed class ExternalDecisionProjection
    {
        /// <summary>Gets the checkpoint.</summary>
        public string Checkpoint { get; init; } = null!;
        /// <summary>Gets the digest.</summary>
        public string Digest { get; init; } = null!;
        /// <summary>Gets the outcome.</summary>
        public string Outcome { get; init; } = null!;
    }
}
