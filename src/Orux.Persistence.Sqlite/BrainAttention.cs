using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainOperations;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class AttentionCommands
{
    internal sealed record AttentionLimit(long Contexts, long DetailBytes);
    private sealed record Episode(string EventId, string Message, string Reply);
    internal sealed record AccessPoint(long Seq, string EventId, string? At);
    internal sealed record Focus(
        string Id,
        string Objective,
        long Revision,
        string Level,
        long DetailBytes,
        string Cue,
        long Visits,
        string LastUse,
        long Intervening,
        long Pending,
        List<AccessPoint> Accesses,
        List<string> Responsibilities);

    internal void InitializeAttention()
    {
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS attention_limits(
                id INTEGER PRIMARY KEY CHECK(id=1),contexts INTEGER,bytes INTEGER
            );
            INSERT OR IGNORE INTO attention_limits VALUES(1,0,1048576);
            CREATE TABLE IF NOT EXISTS dialogue_turns(
                seq INTEGER PRIMARY KEY,event TEXT UNIQUE REFERENCES brain_inbox(event),
                thread TEXT NOT NULL,route TEXT,position INTEGER
            );
            CREATE INDEX IF NOT EXISTS dialogue_order ON dialogue_turns(thread,route,seq);
            CREATE TABLE IF NOT EXISTS dialogue_exclusions(event TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS focus_routes(
                thread TEXT PRIMARY KEY,focus TEXT,objective TEXT
            );
            CREATE TABLE IF NOT EXISTS focus_pins(
                event TEXT PRIMARY KEY REFERENCES brain_inbox(event),focus TEXT,objective TEXT,
                selected_run TEXT,routed INTEGER DEFAULT 0,archived INTEGER DEFAULT 0,
                evaluated INTEGER DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS followup_subjects(
                work TEXT PRIMARY KEY,source TEXT NOT NULL REFERENCES brain_origins(run),
                focus TEXT,objective TEXT,archived INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS subject_active ON followup_subjects(focus)
                WHERE archived=0;
            CREATE TABLE IF NOT EXISTS working_memory(
                id TEXT PRIMARY KEY,objective TEXT,revision INTEGER,level TEXT,
                visits INTEGER,last_use TEXT,activity INTEGER,cue TEXT
            );
            CREATE TABLE IF NOT EXISTS focus_episodes(
                event TEXT PRIMARY KEY REFERENCES brain_inbox(event),focus TEXT,seq INTEGER,
                detail INTEGER,processed INTEGER DEFAULT 0,accessed TEXT,
                archived INTEGER DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS episode_focus ON focus_episodes(focus,seq);
            CREATE VIEW IF NOT EXISTS focus_usage AS
                SELECT id,objective,revision,level,cue,visits,last_use,activity,
                    coalesce((SELECT sum(detail) FROM focus_episodes WHERE focus=id),0)
                    +octet_length(cue)+octet_length(objective) AS size FROM working_memory;
            """);
        writer.Execute(
            $$"""
            CREATE UNIQUE INDEX IF NOT EXISTS episode_order ON focus_episodes(seq);
            CREATE TEMP VIEW pending_obligations AS
                SELECT p.rowid AS seq,p.id,p.thread,p.proposal,o.event,
                    CASE WHEN s.work IS NULL THEN e.focus
                        WHEN s.archived=0 THEN s.focus END AS focus
                FROM brain_promises p JOIN brain_origins o ON o.run=p.source
                LEFT JOIN followup_subjects s ON s.work='{{ReviewPrefix}}'||p.id
                LEFT JOIN focus_episodes e ON e.event=o.event AND e.archived=0
                WHERE p.state IN ('open','queued');
            """);
    }

    // Orientation needs a few cues. Avoid per-subject access and obligation queries here.
    private const int RecentSubjects = 12;

    internal object AttentionCues(string? previous)
    {
        lock (writer.Sync)
        {
            var cues =
                writer.Conversation.FocusEpisodes.AttentionCues(previous, RecentSubjects)
                    .Select(r => new
                    {
                        id = r.Id,
                        objective = r.Objective,
                        revision = r.Revision,
                        cue = r.Cue,
                        pending = r.Pending,
                        count = r.Count,
                        bytes = r.Bytes,
                    }).ToList();
            return new
            {
                limits = LimitsForAttention(),
                count = cues.FirstOrDefault()?.count ?? 0,
                bytes = cues.FirstOrDefault()?.bytes ?? 0,
                older = cues.FirstOrDefault()?.count > RecentSubjects
                    ? OlderSubjects(previous) : null,
                contexts = cues.Select(
                    c => new { c.id, c.objective, c.revision, c.pending, c.cue }),
            };
        }
    }

    // Surface older work outside the recent page. Age is a cue, never a retirement decision.
    private object OlderSubjects(string? previous) =>
        writer.Conversation.WorkingMemory.OlderSubjects(
                                previous,
                                RecentSubjects).Select(r => new
                                {
                                    id = r.Id,
                                    revision = r.Revision,
                                    level = r.Level,
                                    visits = r.Visits,
                                    lastUse = r.LastUse,
                                    pending = r.Pending,
                                    hasObligations = r.HasObligations,
                                }).ToList();

    internal long SubjectCount()
    {
        lock (writer.Sync)
            return (long)writer.Conversation.WorkingMemory.ReadSubjectCount()!;
    }

    internal List<Focus> WorkingContexts(
        long offset = 0,
        long limit = 64,
        string? previous = null)
    {
        if (offset < 0 || limit is < 1 or > 64)
            throw new ApiError(422, "invalid_context_page");
        lock (writer.Sync)
            return writer.Conversation.FocusEpisodes.WorkingContexts(limit, offset, previous)
                .Select(r => new Focus(
                    r.Id,
                    r.Objective,
                    r.Revision,
                    r.Level,
                    r.Size,
                    r.Cue,
                    r.Visits,
                    r.LastUse,
                    r.Intervening,
                    r.Pending,
                    Accesses(r.Id),
                    Responsibilities(r.Id))).ToList();
    }

    internal object FindSubjects(string query, long offset)
    {
        if (query.Length > 256 || offset < 0)
            throw new ApiError(422, "invalid_context_search");
        lock (writer.Sync)
        {
            var rows = writer.Conversation.WorkingMemory.FindSubjects(query, offset).Select(r => new
            {
                id = r.Id,
                objective = r.Objective,
                revision = r.Revision,
                cue = r.Cue,
            }).ToList();
            return new { contexts = rows.Take(12), more = rows.Count > 12 };
        }
    }

    private List<AccessPoint> Accesses(string id) =>
        writer.Conversation.FocusEpisodes.Accesses(id)
            .Select(r => new AccessPoint(r.Seq, r.Event, r.Accessed)).ToList();

    private List<string> Responsibilities(string id) =>
        writer.Promise.BrainPromises.Responsibilities(id);

    internal AttentionLimit LimitsForAttention()
    {
        lock (writer.Sync)
            return writer.Conversation.AttentionLimits.LimitsForAttention()
                .Select(r => new AttentionLimit(r.Contexts, r.Bytes)).Single();
    }

    internal object LimitAttention(long contexts, long bytes) => writer.Write(
        () =>
        {
            if (contexts is < 0 or > int.MaxValue || bytes is < 4096 or > 16777216)
                throw new ApiError(422, "invalid_attention_limit");
            writer.Conversation.AttentionLimits.UpdateLimitAttention(contexts, bytes);
            FitAttention(null);
            Brain.CapacityChanged();
            return LimitsForAttention();
        });

    internal object FocusConversation(string thread, string id, string objective)
    {
        Catalog.Secrets.Reject(objective);
        return writer.Write(
            () =>
            {
                writer.Conversation.FocusRoutes.InsertFocusConversation(thread, id, objective);
                return new { conversationId = thread, contextId = id };
            });
    }

    internal void PinFocus(string eventId, string thread, string message)
    {
        if (WorkKey(eventId, message) is string key)
        {
            PinFollowup(eventId, thread, key);
            return;
        }
        writer.Conversation.FocusPins.InsertPinFocus(eventId, thread, Excerpt(message, 128));
    }

    internal bool HasExplicitRoute(string eventId)
    {
        lock (writer.Sync)
            return writer.Conversation.FocusPins.ReadHasExplicitRoute(eventId) != null;
    }

    internal string? PreviousSubject(string thread)
    {
        lock (writer.Sync)
            return writer.Conversation.FocusEpisodes.ReadPreviousSubject(thread) as string;
    }

    internal void SelectFocus(BrainReceipt item, string id, string? objective)
    {
        writer.Write(() => PinSelection(item, id, objective));
    }

    internal bool PinSelection(BrainReceipt item, string id, string? objective)
    {
        Fields.Key(id);
        Catalog.Secrets.Reject(id);
        if (objective != null)
        {
            if (objective.Length > 256 || string.IsNullOrWhiteSpace(objective)
                || objective.Contains('\0'))
                throw new ApiError(422, "invalid_objective");
            Catalog.Secrets.Reject(objective);
        }
        if (writer.Conversation.FocusPins.UpdatePinSelection(
                item.EventId,
                id,
                objective ?? Excerpt(item.Text, 128),
                item.RunId) == 0)
            throw new ApiError(409, "context_changed");
        return true;
    }

    internal (string Id, string Objective) RouteFocus(BrainReceipt item)
    {
        lock (writer.Sync)
            return writer.Conversation.FocusPins.RouteFocus(item.EventId)
                .Select(r => (r.Focus, r.Objective)).Single();
    }

    internal static string Excerpt(string text, int limit) =>
        text.Length <= limit ? text : string.Concat(text.EnumerateRunes().Take(limit)) + "…";

    internal object? Attention(BrainReceipt item, int limit)
    {
        lock (writer.Sync)
            return HasSubject(item.EventId) ? ReadAttention(item, limit) : null;
    }

    private object ReadAttention(BrainReceipt item, int limit)
    {
        (string id, string objective) = RouteFocus(item);
        string cue = limit == 0 ? "" : writer.Conversation.WorkingMemory.ReadAttention(id) as string
            ?? "";
        IEnumerable<Episode> history =
            writer.Conversation.FocusEpisodes.ReadAttention(id, limit)
                .Select(r => new Episode(r.Event, r.Message, r.Reply));
        return new { id, objective, cue, turns = RecentTurns(history) };
    }

    internal static T[] RecentTurns<T>(IEnumerable<T> history)
    {
        int budget = Math.Min(Capacity.Current.ValueBytes, Capacity.Current.RequestBytes) / 3;
        return history.TakeWhile(
            turn =>
                 (budget -= JsonSerializer.SerializeToUtf8Bytes(
                     turn).Length) >= 0).Reverse().ToArray();
    }

    internal void RecordEpisode(BrainReceipt item, string reply, bool emergency)
    {
        if (!HasSubject(item.EventId))
            return;
        (string id, string objective) = RouteFocus(item);
        // Allocate in settlement order. Arrival order can differ after a deferral.
        writer.Conversation.FocusEpisodes.InsertRecordEpisode(
            item.EventId,
            id,
            reply,
            Now(),
            objective);
        FitAttention(id, emergency);
    }

    private void FitAttention(string? current, bool emergency = true)
    {
        AttentionLimit limits = LimitsForAttention();
        while (OverCapacity(limits))
        {
            if (!emergency)
                throw new ApiError(409, "attention_capacity");
            string? victim = writer.Conversation.FocusPins.ReadFitAttention(current) as string;
            if (victim == null)
            {
                if (current == null || !ReduceFocus(current, false))
                    throw new ApiError(409, "attention_capacity");
            }
            else
                ReduceFocus(victim, true);
        }
    }

    internal object CompactFocus(string id, long expected) => writer.Write(
        () =>
        {
            VerifyReplacement(id, expected);
            if (!ReduceFocus(id, true))
                throw new ApiError(409, "context_retired");
            VerifyDetailLimit();
            return WorkingContexts();
        });

    private bool ReduceFocus(string id, bool allowRetirement)
    {
        string? level = writer.Conversation.WorkingMemory.GetLevelById(id) as string;
        string? next = level switch
        {
            "detailed" => "reduced",
            "reduced" => "condensed",
            "condensed" when allowRetirement => "retired",
            _ => null,
        };
        if (next == null)
            return false;
        writer.Conversation.FocusEpisodes.UpdateReduceFocus(id, next);
        StoreRepresentation(id, next, EmergencyCue(id, next));
        return true;
    }

    private void StoreRepresentation(string id, string level, string summary)
    {
        writer.Conversation.WorkingMemory.UpdateStoreRepresentation(id, level, summary);
        Discovery.OfferReduction(id);
        Brain.CapacityChanged();
        if (level == "retired")
            writer.Conversation.FocusEpisodes.UpdateStoreRepresentation(id);
    }

    // A bounded preview preserves navigation under hard limits without marking evidence read.
    private string EmergencyCue(string id, string level)
    {
        if (level == "retired")
            return "";
        // Prefer an interpreted cue when the current generation already has one.
        if (writer.Conversation.WorkingMemory.ReadEmergencyCue(id) is string summary)
            return Excerpt(summary, 512);
        List<string> excerpts = writer.Conversation.FocusEpisodes.EmergencyCue(
                                id,
                                level == "reduced" ? 4 : 2);
        excerpts.Reverse();
        return string.Join("\n", excerpts);
    }
}
