namespace Orux.Persistence.Sqlite;

internal sealed class TaskUpdatesMap(SqliteWriteContext db)
{
    internal sealed class TaskSamplesRow
    {
        internal long Seq { get; init; }
        internal long Created { get; init; }
        internal string Record { get; init; } = null!;
    }

    internal sealed class TaskObjectiveTaskSamplesRow
    {
        internal string Task { get; init; } = null!;
        internal string Objective { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal object? ReadTrackTask(string task) =>
        db.Scalar(
            """
            SELECT json_extract(record,'$.objective') FROM task_updates
            WHERE task=@task ORDER BY seq LIMIT 1
            """,
            new { task });

    internal List<TaskSamplesRow> TaskSamples(string tId) =>
        db.Query<TaskSamplesRow>(
            """
            WITH estimates AS (
                SELECT seq,created,record FROM task_updates WHERE task=@tId AND
                (json_extract(record,'$.tokens') IS NOT NULL
                OR json_extract(record,'$.elapsedMinutes') IS NOT NULL)
            )
            SELECT seq,created,record FROM estimates
            WHERE seq=(SELECT min(seq) FROM estimates)
                OR seq IN (SELECT seq FROM estimates ORDER BY seq DESC LIMIT 3)
            ORDER BY seq DESC
            """,
            new { tId });

    internal List<TaskObjectiveTaskSamplesRow> TaskSamplesTask(
        string? task,
        string query) =>
        db.Query<TaskObjectiveTaskSamplesRow>(
            """
            WITH first AS (
                SELECT task,min(seq) AS start,max(seq) AS latest FROM task_updates
                WHERE @task IS NULL OR task=@task GROUP BY task
            )
            SELECT f.task,json_extract(a.record,'$.objective') AS objective,
                json_extract(b.record,'$.state') AS State,b.seq FROM first f
            JOIN task_updates a ON a.seq=f.start JOIN task_updates b ON b.seq=f.latest
            WHERE instr(lower(objective),lower(@query))>0 ORDER BY b.seq DESC LIMIT 4
            """,
            new { task, query });

    internal int InsertTrackTask(string task, string eventArg, string? run, string record) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO task_updates(task,event,run,record,created)
            VALUES(@task,@eventArg,@run,@record,unixepoch())
            """,
            new { task, eventArg, run, record });
}
