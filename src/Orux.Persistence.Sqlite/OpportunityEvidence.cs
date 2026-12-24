using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private sealed record OpportunityCue(
        string Origin,
        string Reason,
        string? Review,
        string? Subject
    );

    private void RecordOpportunity(BrainReceipt item)
    {
        if (Conversation.ClosedBlock(item.EventId))
            writer.Exec(
                """
                INSERT OR IGNORE INTO opportunity_cues(origin,reason)
                VALUES($0,'conversation block')
                """,
                item.EventId
            );
        if (HasCommand(item, failedOnly: true))
            writer.Exec(
                """
                INSERT OR IGNORE INTO opportunity_cues(origin,reason)
                SELECT $0,'nonzero exit' WHERE NOT EXISTS(
                    SELECT 1 FROM discovery_items WHERE origin=$0 AND reason='interest'
                    AND state!='discarded')
                """,
                item.EventId
            );
        writer.Exec(
            """
            UPDATE opportunity_cues SET seen=1 WHERE presented IN (
                SELECT run FROM brain_origins WHERE event=$0)
            """,
            item.EventId
        );
    }

    private void RecordReviewCue(string origin, BrainReceipt item) => writer.Exec(
        """
        INSERT INTO opportunity_cues(origin,reason) VALUES($0,$1)
        ON CONFLICT(origin) DO UPDATE SET reason=excluded.reason,presented=NULL,seen=0
        """,
        origin,
        item.EventId
    );

    // The current event owns admission and spending. Earlier cues supply context only.
    // Never grant access to an older transcript or tool invocation through a cue.
    private void AttachOpportunities(string id, string run) => writer.Exec(
        """
        INSERT OR IGNORE INTO discovery_cues(item,origin,reason)
        SELECT $0,origin,reason FROM opportunity_cues WHERE presented=$1 AND seen=0
            AND NOT EXISTS(SELECT 1 FROM discovery_cues WHERE item=$0)
        ORDER BY rowid LIMIT 2
        """,
        id,
        run
    );

    private object PriorOpportunities(string id) => writer.Rows(
        """
        SELECT c.origin,c.reason,substr(b.reply,1,160),e.focus
        FROM discovery_cues c LEFT JOIN brain_inbox b ON b.event=c.reason
        LEFT JOIN focus_episodes e ON e.event=c.origin WHERE c.item=$0
        """,
        r => new OpportunityCue(r.GetString(0), r.GetString(1), Text(r, 2), Text(r, 3)),
        id
    ).Select(CueEvidence).ToArray();

    private object CueEvidence(OpportunityCue cue) => new
    {
        cue.Origin,
        cue.Subject,
        cue.Reason,
        cue.Review,
        effort = ExperienceEffort(cue.Origin),
    };

    internal object? Opportunities(BrainReceipt item) => writer.Write<object?>(
        () =>
        {
            if (!AgentIntake() || !IsOperatorEvent(item.EventId) || !CanCompareEffort(item))
                return null;
            List<OpportunityCue> cues = writer.Rows(
                """
                SELECT c.origin,c.reason,substr(b.reply,1,160),e.focus
                FROM opportunity_cues c LEFT JOIN brain_inbox b ON b.event=c.reason
                LEFT JOIN focus_episodes e ON e.event=c.origin
                WHERE c.seen=0 ORDER BY c.rowid LIMIT 2
                """,
                r => new OpportunityCue(r.GetString(0), r.GetString(1), Text(r, 2), Text(r, 3))
            );
            foreach (OpportunityCue cue in cues)
                writer.Exec(
                    "UPDATE opportunity_cues SET presented=$0 WHERE origin=$1",
                    item.RunId,
                    cue.Origin
                );
            return new
            {
                intake = "agent",
                pending = cues.Select(CueEvidence).ToArray(),
                recentInvestigations = InvestigationCosts(),
                deferred = writer.Rows(
                    """
                    WITH latest AS (
                        SELECT json_extract(interest,'$.opportunity') AS key,max(rowid) AS seq
                        FROM discovery_items WHERE reason='interest' AND interest IS NOT NULL
                            AND state IN ('done','pending','running','backlog') GROUP BY key
                    )
                    SELECT key,substr(json_extract(interest,'$.motivation'),1,128)
                    FROM latest JOIN discovery_items d ON d.rowid=seq
                    WHERE key IS NOT NULL AND json_extract(interest,'$.decision')='defer'
                    ORDER BY seq DESC LIMIT 2
                    """,
                    r => new { opportunity = r.GetString(0), motivation = r.GetString(1) }
                ),
            };
        }
    );

    private object InvestigationCosts() => writer.Rows(
        """
        WITH RECURSIVE recent AS (
            SELECT id,coalesce(json_extract(interest,'$.topic'),subject,reason) AS topic,rowid
            FROM discovery_items WHERE state='done' AND attempts>0 ORDER BY rowid DESC LIMIT 3
        ), tree(item,run) AS (
            SELECT item,run FROM discovery_runs WHERE item IN (SELECT id FROM recent)
            UNION SELECT item,child FROM tree JOIN invocations ON parent=tree.run
        )
        SELECT substr(topic,1,80),coalesce(sum(input+output),0),
            count(*) FILTER (WHERE state!='settled'),coalesce(sum(input),0),coalesce(sum(output),0)
        FROM recent JOIN tree ON item=recent.id JOIN attempts USING(run)
        GROUP BY recent.id ORDER BY recent.rowid DESC
        """,
        r => new
        {
            topic = r.GetString(0),
            tokens = r.GetInt64(1),
            unsettled = r.GetInt64(2),
            inputTokens = r.GetInt64(3),
            outputTokens = r.GetInt64(4),
        }
    );

    private static void AssessInterest(JsonObject request)
    {
        string decision = (string?)request["decision"] ?? "discover";
        if (decision is not ("discover" or "defer" or "dismiss" or "resolve")
            || (long?)request["estimateTokens"] is < 0
            || (long?)request["investmentTokens"] is < 0)
            throw new ApiError(422, "invalid_assessment");
        if (decision != "discover")
            request["priority"] = "dormant";
    }
}
