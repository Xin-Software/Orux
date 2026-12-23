using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void InitializeCheckpointRevision() => writer.Write(
        () =>
        {
            if (writer.Scalar(
                "SELECT 1 FROM pragma_table_info('work_drafts') WHERE name='expected'"
            ) != null)
                return false;
            // A pre-upgrade draft has no verified base. Keep its turn and skip the note.
            writer.Exec("ALTER TABLE work_drafts ADD COLUMN expected INTEGER");
            writer.Exec("ALTER TABLE work_drafts ADD COLUMN route TEXT");
            return true;
        }
    );

    internal object DraftCheckpoint(BrainReceipt item, string body, long expected)
    {
        if (!IsOperatorEvent(item.EventId) || EventGrant(item.EventId) != null)
            throw new ApiError(403, "operator_required");
        if (body.Length > 2048)
            throw new ApiError(422, "checkpoint_too_long");
        Catalog.Secrets.Reject(body);
        return writer.Write(
            () =>
            {
                if (expected != (CurrentCheckpoint(item)?.Revision ?? 0))
                    return (object)new { staged = false, conflict = true };
                int changed = writer.Exec(
                    """
                    INSERT INTO work_drafts(run,body,expected,route)
                    SELECT run,$1,$3,CASE WHEN routed THEN focus END
                    FROM brain_inbox JOIN focus_pins USING(event)
                    WHERE run=$0 AND state='running'
                    AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions WHERE event=$2)
                    ON CONFLICT(run) DO UPDATE SET
                        body=excluded.body,expected=excluded.expected,route=excluded.route
                    """,
                    item.RunId,
                    body.Trim(),
                    item.EventId,
                    expected
                );
                return new { staged = changed == 1 };
            }
        );
    }

    private void CommitCheckpoint(BrainReceipt item)
    {
        if (writer.Scalar(
            "SELECT expected FROM work_drafts WHERE run=$0",
            item.RunId
        ) is long expected && expected == (CurrentCheckpoint(item)?.Revision ?? 0))
            SaveCheckpoint(item);
        writer.Exec("DELETE FROM work_drafts WHERE run=$0", item.RunId);
    }

    private void SaveCheckpoint(BrainReceipt item)
    {
        writer.Exec(
            """
            INSERT OR IGNORE INTO work_checkpoints
            SELECT d.seq,d.thread,d.route,w.body FROM dialogue_turns d
            JOIN brain_inbox b USING(event) JOIN work_drafts w USING(run)
            WHERE d.event=$0 AND w.route IS d.route
            """,
            item.EventId
        );
    }

    internal object? WorkingCheckpoint(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            if (CurrentCheckpoint(item) is not { } note)
                return null;
            if (note.Body.Length == 0)
                return new { revision = note.Revision };
            return new { eventId = note.EventId, text = note.Body, revision = note.Revision };
        }
    }

    private sealed record CheckpointNote(string EventId, string Body, long Revision);

    private CheckpointNote? CurrentCheckpoint(BrainReceipt item)
    {
        string? route = HasExplicitRoute(item.EventId) ? RouteFocus(item).Item1 : null;
        return writer.Rows(
            $"""
            WITH latest AS (
                SELECT seq,body FROM work_checkpoints WHERE thread=$0 AND route IS $1
                ORDER BY seq DESC LIMIT 1
            )
            SELECT d.event,w.body,p.position FROM latest w JOIN dialogue_turns d USING(seq)
            JOIN dialogue_positions p USING(seq)
            JOIN brain_inbox b USING(event) WHERE {EligibleDialogue}
            """,
            r => new CheckpointNote(r.GetString(0), r.GetString(1), r.GetInt64(2)),
            item.ConversationId,
            route
        ).SingleOrDefault();
    }
}
