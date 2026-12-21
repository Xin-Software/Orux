using System.Text.Json;
using System.Text.Json.Nodes;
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
        bool pendingOnly = false,
        BrainReceipt? current = null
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
            ).SingleOrDefault() ?? NewSubject(id, current);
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

    private HistoryPage NewSubject(string id, BrainReceipt? item)
    {
        if (item == null || !SelectedSubject(item, id))
            throw new ApiError(404, "unknown_context");
        long revision = writer.Scalar(
            "SELECT revision FROM working_memory WHERE id=$0",
            id
        ) as long? ?? 0;
        return new(id, RouteFocus(item).Objective, revision, "new", "", [], false);
    }

    private bool SelectedSubject(BrainReceipt item, string id) =>
        writer.Scalar(
            """
            SELECT 1 FROM focus_pins JOIN brain_inbox USING(event)
            WHERE event=$0 AND focus=$1 AND selected_run=run AND run=$2 AND state='running'
                AND archived=0 AND evaluated=0
            """,
            item.EventId,
            id,
            item.RunId
        ) != null;

    internal object? CurrentExperience(BrainReceipt item, HistoryPage page)
    {
        lock (writer.Sync)
        {
            if (!SelectedSubject(item, page.Id))
                return null;
            BrainDisposition? decision = Decision(item) is string saved
                ? BrainDisposition.Read(saved) : null;
            return new
            {
                item.EventId,
                item.RunId,
                contextId = page.Id,
                message = item.Text,
                checkpointEligible = decision != null && !page.More && page.Turns.Length < 32,
                proposedReply = decision?.Reply,
                decision,
                item.Sources,
            };
        }
    }

    internal object ManageFocus(BrainReceipt item, JsonObject request, bool retire)
    {
        string id = Fields.Key((string?)request["contextId"]);
        long expected = (long?)request["expectedRevision"]
            ?? throw new ApiError(422, "missing_revision");
        string level = retire ? "retired" : (string?)request["level"] ?? "condensed";
        if (!retire && level is not ("reduced" or "condensed"))
            throw new ApiError(422, "invalid_representation");
        string[] events = request["events"]?.Deserialize<string[]>() ?? [];
        string summary = (string?)request["summary"] ?? "";
        var replacement = new Replacement(id, expected, level, summary, events);
        CommitLearning(item, [], replacement, null, null);
        return new { contextId = id, revision = expected + 1, level };
    }

    internal object ReviewFocus(Replacement replacement) => writer.Write(
        () =>
        {
            ReplaceFocus(replacement);
            return WorkingContexts();
        }
    );

    // The caller commits learning and replacement in the same write transaction.
    private void ReplaceFocus(Replacement replacement, BrainReceipt? active = null)
    {
        (string id, long expected, string level, string summary, string[] events) = replacement;
        bool includesCurrent = active != null && events.LastOrDefault() == active.EventId;
        if (includesCurrent)
            CheckpointExperience(active!, id);
        else if (active != null && SelectedSubject(active, id))
            EnsureSubject(active, id);
        VerifyReplacement(id, expected, active?.EventId);
        ValidateRepresentation(level, summary);
        List<string> pending = writer.Rows(
            """
            SELECT event FROM focus_episodes WHERE focus=$0 AND processed=0 AND archived=0
            ORDER BY seq LIMIT 33
            """,
            r => r.GetString(0),
            id
        );
        if (includesCurrent)
            pending.Add(active!.EventId);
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

    private void ValidateRepresentation(string level, string summary)
    {
        if (level is not ("reduced" or "condensed" or "retired"))
            throw new ApiError(422, "invalid_representation");
        if (summary.Length > 4096 || summary.Contains('\0')
            || (level != "retired" && string.IsNullOrWhiteSpace(summary)))
            throw new ApiError(422, "invalid_representation");
        Catalog.Secrets.Reject(summary);
    }

    // Carry the checkpoint across recovery without recording a proposal as a settled reply.
    private void CheckpointExperience(BrainReceipt item, string id)
    {
        if (!SelectedSubject(item, id) || Decision(item) == null)
            throw new ApiError(409, "invalid_checkpoint");
        if (!ProcedureCommitted(item.RunId!))
        {
            writer.Exec("SAVEPOINT check_disposition");
            ApplyCommitments(item, BrainDisposition.Read(Decision(item)!));
            writer.Exec("ROLLBACK TO check_disposition; RELEASE check_disposition");
        }
        writer.Exec("UPDATE focus_pins SET evaluated=1 WHERE event=$0", item.EventId);
        EnsureSubject(item, id);
    }

    private void EnsureSubject(BrainReceipt item, string id) =>
        writer.Exec(
            """
            INSERT INTO working_memory VALUES($0,$1,0,'detailed',0,$2,0,'')
            ON CONFLICT(id) DO UPDATE SET objective=$1,level='detailed',cue='',visits=0
                WHERE level='retired'
            """,
            id,
            RouteFocus(item).Objective,
            Now()
        );

    private void VerifyDetailLimit()
    {
        AttentionLimit limits = LimitsForAttention();
        if (OverCapacity(limits))
            throw new ApiError(409, "attention_capacity");
    }

    private bool OverCapacity(AttentionLimit limits) =>
        writer.Scalar(
            """
            SELECT 1 FROM (SELECT count(*) AS n,sum(size) AS bytes FROM focus_usage
                WHERE level!='retired') WHERE ($0>0 AND n>$0) OR bytes>$1
            """,
            limits.Contexts,
            limits.DetailBytes
        ) != null;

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
