using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Follow only the selected event's execution trees. A retry, review or investigation
    // may still be running. The post-failure count is a subset, not an additional charge.
    private object ExperienceEffort(string origin) => writer.Rows(
        """
        WITH RECURSIVE roots(run,layer) AS (
            SELECT run,'work' FROM brain_origins WHERE event=$0
            UNION
            SELECT o.run,'review' FROM brain_origins b JOIN brain_promises p ON p.source=b.run
            JOIN brain_origins o ON o.event IN ($1||p.id,$2||p.id) WHERE b.event=$0
            UNION
            SELECT r.run,'discovery' FROM discovery_items d JOIN discovery_runs r ON r.item=d.id
            WHERE d.origin=$0 OR d.id IN (SELECT item FROM discovery_members WHERE event=$0)
        ), tree(run,layer) AS (
            SELECT * FROM roots UNION
            SELECT i.child,t.layer FROM tree t JOIN invocations i ON i.parent=t.run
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
            coalesce(sum(input+output) FILTER (WHERE layer='discovery'),0)
        FROM usage
        """,
        row => new
        {
            commands = row.GetInt64(0),
            nonzeroExits = row.GetInt64(1),
            unsettled = row.GetInt64(2),
            inputTokens = row.GetInt64(3),
            outputTokens = row.GetInt64(4),
            afterFirstFailureTokens = row.GetInt64(5),
            reviewTokens = row.GetInt64(6),
            discoveryTokens = row.GetInt64(7),
        },
        origin,
        ReviewPrefix,
        ReconsiderPrefix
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
