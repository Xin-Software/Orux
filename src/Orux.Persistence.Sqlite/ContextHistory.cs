using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal sealed record Observation(
        long Seq,
        string EventId,
        string Message,
        string Reply,
        bool Evaluated,
        bool Archived,
        string RunId
    );

    internal sealed record HistoryPage(
        string Id,
        string Objective,
        long Revision,
        string Level,
        string Cue,
        Observation[] Turns,
        bool More
    );

    internal HistoryPage ContextHistory(
        string id,
        long after = 0,
        bool archive = false,
        bool pendingOnly = false
    )
    {
        lock (writer.Sync)
        {
            HistoryPage page = writer.Rows(
                """
                SELECT objective,revision,level,cue FROM working_memory
                WHERE id=$0 AND (level!='retired' OR $1)
                """,
                r => new HistoryPage(
                    id,
                    r.GetString(0),
                    r.GetInt64(1),
                    r.GetString(2),
                    r.GetString(3),
                    [],
                    false
                ),
                id,
                archive
            ).SingleOrDefault() ?? throw new ApiError(404, "unknown_context");
            List<Observation> rows = writer.Rows(
                """
                SELECT e.seq,e.event,b.message,b.reply,e.processed,e.archived,b.run
                FROM focus_episodes e JOIN brain_inbox b USING(event)
                WHERE e.focus=$0 AND e.seq>$1 AND ($2 OR e.archived=0)
                    AND (NOT $3 OR e.processed=0) ORDER BY e.seq LIMIT 33
                """,
                r => new Observation(
                    r.GetInt64(0),
                    r.GetString(1),
                    r.GetString(2),
                    r.GetString(3),
                    r.GetBoolean(4),
                    r.GetBoolean(5),
                    r.GetString(6)
                ),
                id,
                after,
                archive,
                pendingOnly
            );
            int budget = Math.Min(Capacity.Current.ValueBytes, Capacity.Current.RequestBytes) / 2;
            Observation[] turns = rows.Take(32).TakeWhile(
                row => (budget -= JsonSerializer.SerializeToUtf8Bytes(row).Length) >= 0
            ).ToArray();
            if (rows.Count > 0 && turns.Length == 0)
                throw new ApiError(413, "context_turn_too_large");
            return page with { Turns = turns, More = rows.Count > turns.Length };
        }
    }

    internal object ReviewFocus(
        string id,
        long expected,
        string level,
        string summary,
        string[] events
    ) => writer.Write(
        () =>
        {
            ReplaceFocus(id, expected, level, summary, events);
            return WorkingContexts();
        }
    );

    // The caller commits learning and replacement in the same write transaction.
    internal void ReplaceFocus(
        string id,
        long expected,
        string level,
        string summary,
        string[] events,
        string? activeEvent = null
    )
    {
        VerifyReplacement(id, expected, activeEvent);
        if (level is not ("reduced" or "condensed" or "retired"))
            throw new ApiError(422, "invalid_representation");
        if (summary.Length > 4096 || summary.Contains('\0')
            || (level != "retired" && string.IsNullOrWhiteSpace(summary)))
            throw new ApiError(422, "invalid_representation");
        Catalog.Secrets.Reject(summary);
        List<string> pending = writer.Rows(
            """
            SELECT event FROM focus_episodes WHERE focus=$0 AND processed=0 AND archived=0
            ORDER BY seq LIMIT 33
            """,
            r => r.GetString(0),
            id
        );
        if (events.Length > 32 || !pending.Take(events.Length).SequenceEqual(events))
            throw new ApiError(409, "invalid_checkpoint");
        if (pending.Count > events.Length && (level != "reduced" || events.Length == 0))
            throw new ApiError(409, "invalid_checkpoint");
        writer.Exec(
            """
            UPDATE focus_episodes SET processed=1 WHERE focus=$0
                AND event IN (SELECT value FROM json_each($1));
            UPDATE focus_episodes SET detail=0 WHERE focus=$0 AND processed=1
                AND ($2!='reduced' OR seq<(SELECT max(seq) FROM focus_episodes WHERE focus=$0));
            """,
            id,
            JsonSerializer.Serialize(events),
            level
        );
        StoreRepresentation(id, level, summary);
        VerifyDetailLimit();
    }

    private void VerifyDetailLimit()
    {
        AttentionLimit limits = LimitsForAttention();
        if (writer.Scalar(
            "SELECT sum(size) FROM focus_usage WHERE level!='retired'"
        ) is long size && size > limits.DetailBytes)
            throw new ApiError(409, "attention_capacity");
    }

    private void VerifyReplacement(string id, long expected, string? activeEvent = null)
    {
        if (writer.Scalar(
            "SELECT 1 FROM working_memory WHERE id=$0 AND revision=$1 AND level!='retired'",
            id,
            expected
        ) == null)
            throw new ApiError(409, "context_changed");
        if (writer.Scalar(
            """
            SELECT 1 FROM focus_pins JOIN brain_inbox USING(event)
            WHERE focus=$0 AND state='running' AND event IS NOT $1
            """,
            id,
            activeEvent
        ) != null)
            throw new ApiError(409, "context_active");
    }
}
