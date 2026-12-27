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

    public string? GetKeyByRun(string run) =>
        db.Scalar<string>("SELECT key FROM external WHERE run=@run", new { run });

    public string? GetValueByRun(string run) =>
        db.Scalar<string>("SELECT value FROM external WHERE run=@run", new { run });

    public string? ReadExternalInputTarget(string run, string revision) =>
        db.Scalar<string>(
            """
            SELECT remote FROM external JOIN runs ON runs.id=external.run WHERE run=@run AND
                revision=@revision AND runs.state='suspended'
            """,
            new { run, revision });

    public bool TryCreateIntent(
        string run,
        string key,
        string revision,
        string now) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO external(run,key,revision,polls,due) SELECT id,@key,@revision,
                0,@now FROM runs WHERE id=@run AND state='running'
            """,
            new { run, key, revision, now }) == 1;

    public void SchedulePoll(string runId, string due) =>
        db.Execute(
            "UPDATE external SET polls=polls+1,due=@due WHERE run=@runId",
            new { runId, due });

    public void AcceptExternal(string run, string id) =>
        db.Execute("UPDATE external SET remote=@id WHERE run=@run", new { run, id });

    public void ScheduleDecisionPoll(string run, string due) =>
        db.Execute("UPDATE external SET due=@due WHERE run=@run", new { run, due });

    public void SetExternalValue(string run, string value) =>
        db.Execute("UPDATE external SET value=@value WHERE run=@run", new { run, value });
}
