namespace Orux.Persistence.Sqlite;

internal sealed class TaskEventsMap(SqliteWriteContext db)
{
    internal sealed class ExperienceEffortRow
    {
        internal long Commands { get; init; }
        internal long NonzeroExits { get; init; }
        internal long Unsettled { get; init; }
        internal long InputTokens { get; init; }
        internal long OutputTokens { get; init; }
        internal long AfterFirstFailureTokens { get; init; }
        internal long ReviewTokens { get; init; }
        internal long DiscoveryTokens { get; init; }
        internal double ElapsedSeconds { get; init; }
        internal double ExecutionSpanSeconds { get; init; }
        internal long Stimuli { get; init; }
        internal long Requests { get; init; }
        internal bool WorkComplete { get; init; }
    }

    internal List<ExperienceEffortRow> ExperienceEffort(
        string? origin,
        string reviewPrefix,
        string reconsiderPrefix,
        string? task) =>
        db.Query<ExperienceEffortRow>(
            """
            WITH RECURSIVE events(event) AS (
                SELECT @origin WHERE @origin IS NOT NULL UNION
                SELECT event FROM task_events WHERE task=@task
            ), roots(run,layer) AS (
                SELECT run,'work' FROM brain_origins WHERE event IN events
                UNION
            SELECT o.run,'review' FROM brain_origins b JOIN brain_promises p ON p.source=b.run
                JOIN brain_origins o ON o.event IN (@reviewPrefix||p.id,
                @reconsiderPrefix||p.id) WHERE b.event IN events
                UNION
                SELECT r.run,'discovery' FROM discovery_items d JOIN brain_origins r ON
                r.discovery_item=d.id
                WHERE d.origin IN events OR d.id IN (
                    SELECT item FROM discovery_members WHERE event IN events)
            ), tree(run,layer) AS (
                SELECT * FROM roots UNION
                SELECT i.child,t.layer FROM tree t JOIN invocations i ON i.parent=t.run
            ), spans AS (
                SELECT id,unixepoch(created,'subsec') AS start,
                    unixepoch(updated,'subsec') AS finish FROM runs
                WHERE id IN (SELECT run FROM tree WHERE layer='work')
            ), intervals AS (
                SELECT *,max(finish) OVER (ORDER BY start,id ROWS BETWEEN UNBOUNDED PRECEDING
                    AND 1 PRECEDING) AS prior FROM spans
            ), commands AS (
                SELECT c.settled,p.exit_code FROM tree t JOIN local_calls c ON c.run=t.run
            LEFT JOIN process_results p ON p.call=c.id WHERE t.layer='work' AND c.tool='shell'
            ), usage AS (
                SELECT t.layer,a.started,a.state,a.input,a.output FROM tree t
                JOIN attempts a ON a.run=t.run
            )
            SELECT (SELECT count(*) FROM commands) AS Commands, (SELECT count(*) FROM commands
                WHERE exit_code!=0) AS NonzeroExits, count(*) FILTER (WHERE state!='settled')
                AS Unsettled, coalesce(sum(input) FILTER (WHERE layer='work'),0) AS
                InputTokens , coalesce(sum(output) FILTER (WHERE layer='work'),0) AS
                OutputTokens , coalesce(sum(input+output) FILTER (WHERE layer='work' AND
                started>=(
                    SELECT min(settled) FROM commands WHERE exit_code!=0)),0) AS
                AfterFirstFailureTokens , coalesce(sum(input+output) FILTER (WHERE
                layer='review'),0) AS ReviewTokens, coalesce(sum(input+output) FILTER (WHERE
                layer='discovery'),0) AS DiscoveryTokens, (SELECT
                coalesce(max(finish)-min(start),0) FROM spans) AS ElapsedSeconds, (SELECT
                coalesce(sum(max(0,finish-max(start,coalesce(prior,start)))),0)
                    FROM intervals) AS ExecutionSpanSeconds, (SELECT count(*) FROM events) AS
                Stimuli , count(*) FILTER (WHERE layer='work') AS Requests, count(*) FILTER
                (WHERE layer='work' AND state!='settled')=0
                    AND NOT EXISTS(SELECT 1 FROM commands WHERE exit_code IS NULL) AS
                WorkComplete FROM usage
            """,
            new { origin, reviewPrefix, reconsiderPrefix, task });

    internal object? GetTaskByEvent(string eventId) =>
        db.Scalar("SELECT task FROM task_events WHERE event=@eventId", new { eventId });

    internal int InsertTrackTask(string eventArg, string task) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO task_events(event,task) VALUES(@eventArg,@task)
            """,
            new { eventArg, task });
}
