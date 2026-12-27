namespace Orux.Persistence.Sqlite;

internal sealed class SqliteExternalMap(SqliteWriteContext db) : ExternalMap
{

    public override List<ExternalStatusRow> ExternalStatus(string run) =>
        db.Query<ExternalStatusRow>(
            """
            SELECT remote,revision,polls,remote_checkpoint AS Checkpoint
            FROM external JOIN runs ON runs.id=external.run WHERE run=@run
            """,
            new { run });

    public override object? GetKeyByRun(string run) =>
        db.Scalar("SELECT key FROM external WHERE run=@run", new { run });

    public override object? GetValueByRun(string run) =>
        db.Scalar("SELECT value FROM external WHERE run=@run", new { run });

    public override object? ReadExternalInputTarget(string run, string revision) =>
        db.Scalar(
            """
            SELECT remote FROM external JOIN runs ON runs.id=external.run WHERE run=@run AND
                revision=@revision AND runs.state='suspended'
            """,
            new { run, revision });

    public override int InsertCreateExternalIntent(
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

    public override int UpdateDueExternal(string runId, string due) =>
        db.Execute(
            "UPDATE external SET polls=polls+1,due=@due WHERE run=@runId",
            new { runId, due });

    public override int UpdateExternalAccepted(string run, string id) =>
        db.Execute("UPDATE external SET remote=@id WHERE run=@run", new { run, id });

    public override int UpdateExternalDecisionOutcome(string run, string due) =>
        db.Execute("UPDATE external SET due=@due WHERE run=@run", new { run, due });

    public override int UpdateExternalReady(string run, string value) =>
        db.Execute("UPDATE external SET value=@value WHERE run=@run", new { run, value });
}
