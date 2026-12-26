namespace Orux.Persistence.Sqlite;

internal sealed class ExternalMap(SqliteWriteContext db)
{
    internal sealed class ExternalStatusRow
    {
        internal string? Remote { get; init; }
        internal string? Checkpoint { get; init; }
        internal string Revision { get; init; } = null!;
        internal int Polls { get; init; }
    }

    internal List<ExternalStatusRow> ExternalStatus(string run) =>
        db.Query<ExternalStatusRow>(
            """
            SELECT remote,revision,polls,remote_checkpoint AS Checkpoint
            FROM external JOIN runs ON runs.id=external.run WHERE run=@run
            """,
            new { run });

    internal object? GetKeyByRun(string run) =>
        db.Scalar("SELECT key FROM external WHERE run=@run", new { run });

    internal object? GetValueByRun(string run) =>
        db.Scalar("SELECT value FROM external WHERE run=@run", new { run });

    internal object? ReadExternalInputTarget(string run, string revision) =>
        db.Scalar(
            """
            SELECT remote FROM external JOIN runs ON runs.id=external.run WHERE run=@run AND
                revision=@revision AND runs.state='suspended'
            """,
            new { run, revision });

    internal int InsertCreateExternalIntent(string run, string key, string revision, string now) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO external(run,key,revision,polls,due) SELECT id,@key,@revision,
                0,@now FROM runs WHERE id=@run AND state='running'
            """,
            new { run, key, revision, now });

    internal int UpdateDueExternal(string runId, string due) =>
        db.Execute(
            "UPDATE external SET polls=polls+1,due=@due WHERE run=@runId",
            new { runId, due });

    internal int UpdateExternalAccepted(string run, string id) =>
        db.Execute("UPDATE external SET remote=@id WHERE run=@run", new { run, id });

    internal int UpdateExternalDecisionOutcome(string run, string due) =>
        db.Execute("UPDATE external SET due=@due WHERE run=@run", new { run, due });

    internal int UpdateExternalReady(string run, string value) =>
        db.Execute("UPDATE external SET value=@value WHERE run=@run", new { run, value });
}
