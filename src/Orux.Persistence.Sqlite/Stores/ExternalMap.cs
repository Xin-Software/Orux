namespace Orux.Persistence.Sqlite;

[LedgerTable("External")]
internal sealed partial class SqliteDispatchStore
{
    public List<ExternalStatusProjection> ExternalStatus(string run) =>
        db.Query<ExternalStatusProjection>(
            """
            SELECT remote,revision,polls,remote_checkpoint AS Checkpoint
            FROM external JOIN runs ON runs.id=external.run WHERE run=@run
            """,
            new { run });

    public object? GetKeyByRun(string run) =>
        db.Scalar("SELECT key FROM external WHERE run=@run", new { run });

    public object? GetValueByRun(string run) =>
        db.Scalar("SELECT value FROM external WHERE run=@run", new { run });

    public object? ReadExternalInputTarget(string run, string revision) =>
        db.Scalar(
            """
            SELECT remote FROM external JOIN runs ON runs.id=external.run WHERE run=@run AND
                revision=@revision AND runs.state='suspended'
            """,
            new { run, revision });

    public int InsertCreateExternalIntent(
        string run,
        string key,
        string revision,
        string now) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO external(run,key,revision,polls,due) SELECT id,@key,@revision,
                0,@now FROM runs WHERE id=@run AND state='running'
            """,
            new { run, key, revision, now });

    public int UpdateDueExternal(string runId, string due) =>
        db.Execute(
            "UPDATE external SET polls=polls+1,due=@due WHERE run=@runId",
            new { runId, due });

    public int UpdateExternalAccepted(string run, string id) =>
        db.Execute("UPDATE external SET remote=@id WHERE run=@run", new { run, id });

    public int ScheduleDecisionPoll(string run, string due) =>
        db.Execute("UPDATE external SET due=@due WHERE run=@run", new { run, due });

    public int UpdateExternalReady(string run, string value) =>
        db.Execute("UPDATE external SET value=@value WHERE run=@run", new { run, value });
}
