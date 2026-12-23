using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal object DraftCheckpoint(BrainReceipt item, string body)
    {
        if (!IsOperatorEvent(item.EventId) || EventGrant(item.EventId) != null)
            throw new ApiError(403, "operator_required");
        if (body.Length > 2048)
            throw new ApiError(422, "checkpoint_too_long");
        Catalog.Secrets.Reject(body);
        return writer.Write(
            () =>
            {
                int changed = writer.Exec(
                    """
                    INSERT INTO work_drafts(run,body)
                    SELECT run,$1 FROM brain_inbox WHERE run=$0 AND state='running'
                    AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions WHERE event=$2)
                    ON CONFLICT(run) DO UPDATE SET body=excluded.body
                    """,
                    item.RunId,
                    body.Trim(),
                    item.EventId
                );
                return new { staged = changed == 1 };
            }
        );
    }

    private void CommitCheckpoint(BrainReceipt item)
    {
        if (writer.Scalar("SELECT 1 FROM work_drafts WHERE run=$0", item.RunId) == null)
            return;
        writer.Exec(
            """
            INSERT OR IGNORE INTO work_checkpoints
            SELECT d.seq,d.thread,d.route,w.body FROM dialogue_turns d
            JOIN brain_inbox b USING(event) JOIN work_drafts w USING(run)
            WHERE d.event=$0
            """,
            item.EventId
        );
        writer.Exec("DELETE FROM work_drafts WHERE run=$0", item.RunId);
    }

    internal object? WorkingCheckpoint(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            string? route = HasExplicitRoute(item.EventId) ? RouteFocus(item).Item1 : null;
            return writer.Rows(
                $"""
                WITH latest AS (
                    SELECT seq,body FROM work_checkpoints WHERE thread=$0 AND route IS $1
                    ORDER BY seq DESC LIMIT 1
                )
                SELECT d.event,w.body FROM latest w JOIN dialogue_turns d USING(seq)
                JOIN brain_inbox b USING(event) WHERE w.body!='' AND {EligibleDialogue}
                """,
                r => new { eventId = r.GetString(0), text = r.GetString(1) },
                item.ConversationId,
                route
            ).SingleOrDefault();
        }
    }
}
