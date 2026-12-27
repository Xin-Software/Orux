namespace Orux.Persistence.Sqlite;

[LedgerTable("TaskUpdates")]
internal sealed partial class SqliteTaskStore
{
    private object? ReadTrackTask(string task) =>
        db.Scalar(
            """
            SELECT json_extract(record,'$.objective') FROM task_updates
            WHERE task=@task ORDER BY seq LIMIT 1
            """,
            new { task });

    public List<TaskSamplesProjection> TaskSamples(string tId) =>
        db.Query<TaskSamplesProjection>(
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

    public List<TaskObjectiveTaskSamplesProjection> TaskSamplesTask(
        string? task,
        string query) =>
        db.Query<TaskObjectiveTaskSamplesProjection>(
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

    private int AppendEstimate(
        string task,
        string eventArg,
        string? run,
        string record) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO task_updates(task,event,run,record,created)
            VALUES(@task,@eventArg,@run,@record,unixepoch())
            """,
            new { task, eventArg, run, record });

    public TrackedTask Load(string task) => new(task, ReadTrackTask(task) as string);

    public bool Save(TrackedTask task, string eventId, string? run, string record)
    {
        BindTaskEvent(eventId, task.Id);
        if (GetTaskByEvent(eventId) as string != task.Id)
            return false;
        AppendEstimate(task.Id, eventId, run, record);
        return true;
    }
}
