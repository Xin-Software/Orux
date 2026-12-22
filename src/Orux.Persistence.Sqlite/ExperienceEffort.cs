using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Follow only the selected event's execution trees. A retry, review or investigation
    // may still be running. The post-failure count is a subset, not an additional charge.
    private sealed record Effort
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public bool WorkComplete { get; init; }
        public long Requests { get; init; }
        public long Commands { get; init; }
        public long NonzeroExits { get; init; }
        public long Unsettled { get; init; }
        public long InputTokens { get; init; }
        public long OutputTokens { get; init; }
        public long AfterFirstFailureTokens { get; init; }
        public long ReviewTokens { get; init; }
        public long DiscoveryTokens { get; init; }
        public double ElapsedSeconds { get; init; }
        public double ExecutionSpanSeconds { get; init; }
        public long Stimuli { get; init; }
    }

    private Effort ExperienceEffort(string? origin, string? task = null) =>
        writer.Rows(
        """
        WITH RECURSIVE events(event) AS (
            SELECT $0 WHERE $0 IS NOT NULL UNION
            SELECT event FROM task_events WHERE task=$3
        ), roots(run,layer) AS (
            SELECT run,'work' FROM brain_origins WHERE event IN events
            UNION
            SELECT o.run,'review' FROM brain_origins b JOIN brain_promises p ON p.source=b.run
            JOIN brain_origins o ON o.event IN ($1||p.id,$2||p.id) WHERE b.event IN events
            UNION
            SELECT r.run,'discovery' FROM discovery_items d JOIN discovery_runs r ON r.item=d.id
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
        SELECT (SELECT count(*) FROM commands),
            (SELECT count(*) FROM commands WHERE exit_code!=0),
            count(*) FILTER (WHERE state!='settled'),
            coalesce(sum(input) FILTER (WHERE layer='work'),0),
            coalesce(sum(output) FILTER (WHERE layer='work'),0),
            coalesce(sum(input+output) FILTER (WHERE layer='work' AND started>=(
                SELECT min(settled) FROM commands WHERE exit_code!=0)),0),
            coalesce(sum(input+output) FILTER (WHERE layer='review'),0),
            coalesce(sum(input+output) FILTER (WHERE layer='discovery'),0),
            (SELECT coalesce(max(finish)-min(start),0) FROM spans),
            (SELECT coalesce(sum(max(0,finish-max(start,coalesce(prior,start)))),0)
                FROM intervals),
            (SELECT count(*) FROM events),count(*) FILTER (WHERE layer='work'),
            count(*) FILTER (WHERE layer='work' AND state!='settled')=0
                AND NOT EXISTS(SELECT 1 FROM commands WHERE exit_code IS NULL)
        FROM usage
        """,
        row => new Effort
        {
            Commands = row.GetInt64(0),
            NonzeroExits = row.GetInt64(1),
            Unsettled = row.GetInt64(2),
            InputTokens = row.GetInt64(3),
            OutputTokens = row.GetInt64(4),
            AfterFirstFailureTokens = row.GetInt64(5),
            ReviewTokens = row.GetInt64(6),
            DiscoveryTokens = row.GetInt64(7),
            ElapsedSeconds = row.GetDouble(8),
            ExecutionSpanSeconds = row.GetDouble(9),
            Stimuli = row.GetInt64(10),
            Requests = row.GetInt64(11),
            WorkComplete = row.GetBoolean(12),
        },
        origin,
        ReviewPrefix,
        ReconsiderPrefix,
        task
    ).Single();

    // Only compare retained operator experiences cited by current, visible procedures.
    // A citation provides context for comparison. It does not prove procedure use.
    internal object[] ProcedureEffort(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            if (item.RunId is not string run || !CanCompareEffort(item))
                return [];
            string? profile = IsDiscovery(item.EventId)
                ? OriginProfile(run) : CommandProfile(run) ?? "none";
            return writer.Rows(
                """
                WITH visible AS (
                    SELECT id,revision FROM memory_presentations WHERE run=$0
                    UNION SELECT id,revision FROM learning_reads WHERE run=$0
                )
                SELECT DISTINCT d.id,d.revision,e.event,e.seq FROM visible v
                JOIN documents d USING(id,revision) JOIN learned_documents l USING(id,revision)
                JOIN json_each(l.evidence) j JOIN focus_episodes e ON e.event=j.value
                JOIN brain_inbox b ON b.event=e.event JOIN runs r ON r.id=b.run
                LEFT JOIN session_environments s ON s.session=r.session
                WHERE d.owner='local' AND d.personal=1 AND d.name=$1 AND instr(e.event,' ')=0
                    AND coalesce(substr(s.environment,2),'none')=$2
                    AND NOT EXISTS(SELECT 1 FROM memory_challenges WHERE target=d.id)
                ORDER BY e.seq DESC,d.id LIMIT 3
                """,
                r => (Id: r.GetString(0), Revision: r.GetInt64(1), Event: r.GetString(2)),
                run,
                ProcedureMemory,
                profile
            ).Select(
                x => (object)new
                {
                    id = x.Id,
                    revision = x.Revision,
                    effort = ExperienceEffort(x.Event),
                }
            ).ToArray();
        }
    }

    private bool CanCompareEffort(BrainReceipt item) =>
        (IsOperatorEvent(item.EventId) || IsDiscovery(item.EventId)) && writer.Scalar(
            """
            SELECT 1 FROM brain_inbox WHERE run=$0 AND event=$1
            AND state IN ('running','discovering')
            """,
            item.RunId,
            item.EventId
        ) != null;
}
