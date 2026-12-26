using static Orux.Persistence.Sqlite.ConversationAttention;
using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ConversationAttention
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
    internal const int RecentSubjects = 12;

    // Surface older work outside the recent page. Age is a cue, never a retirement decision.
    internal object OlderSubjects(string? previous) =>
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

    internal object FocusConversation(string thread, string id, string objective)
    {
        Catalog.Secrets.Reject(objective);
        return writer.Commands.Send<FocusConversationCommand, object>(
            new FocusConversationCommand(thread, id, objective)).Value;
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

    internal static string Excerpt(string text, int limit) =>
        text.Length <= limit ? text : string.Concat(text.EnumerateRunes().Take(limit)) + "…";

    internal object ReadAttention(BrainReceipt item, int limit)
    {
        (string id, string objective) = writer.Queries.Get<
            RouteFocusQuery,
            (string Id, string Objective)>(new RouteFocusQuery(item)).Value;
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
        (string id, string objective) = writer.Queries.Get<
            RouteFocusQuery,
            (string Id, string Objective)>(new RouteFocusQuery(item)).Value;
        // Allocate in settlement order. Arrival order can differ after a deferral.
        writer.Conversation.FocusEpisodes.InsertRecordEpisode(
            item.EventId,
            id,
            reply,
            Now(),
            objective);
        FitAttention(id, emergency);
    }

    internal void FitAttention(string? current, bool emergency = true)
    {
        AttentionLimit limits = writer.Queries.Get<LimitsForAttentionQuery, AttentionLimit>(
            new LimitsForAttentionQuery()).Value;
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

    internal bool ReduceFocus(string id, bool allowRetirement)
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
        Journal.CapacityChanged();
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

internal sealed record AttentionCuesQuery(string? Previous)
    : IQuery<object>;

internal sealed class AttentionCuesHandler(
    SqliteWriteContext writer,
    ConversationAttention ledger)
    : QueryHandler<AttentionCuesQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(AttentionCuesQuery message)
    {
        string? previous = message.Previous;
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
                limits = writer.Queries.Get<LimitsForAttentionQuery, AttentionLimit>(
                    new LimitsForAttentionQuery()).Value,
                count = cues.FirstOrDefault()?.count ?? 0,
                bytes = cues.FirstOrDefault()?.bytes ?? 0,
                older = cues.FirstOrDefault()?.count > RecentSubjects
                    ? ledger.OlderSubjects(previous) : null,
                contexts = cues.Select(
                    c => new { c.id, c.objective, c.revision, c.pending, c.cue }),
            };
        }
    }
}

internal sealed record SubjectCountQuery()
    : IQuery<long>;

internal sealed class SubjectCountHandler(SqliteWriteContext writer)
    : QueryHandler<SubjectCountQuery, long>
{
    /// <inheritdoc />
    protected override long Execute(SubjectCountQuery message)
    {
        lock (writer.Sync)
            return (long)writer.Conversation.WorkingMemory.ReadSubjectCount()!;
    }
}

internal sealed record LimitsForAttentionQuery()
    : IQuery<AttentionLimit>;

internal sealed class LimitsForAttentionHandler(SqliteWriteContext writer)
    : QueryHandler<LimitsForAttentionQuery, AttentionLimit>
{
    /// <inheritdoc />
    protected override AttentionLimit Execute(LimitsForAttentionQuery message)
    {
        lock (writer.Sync)
            return writer.Conversation.AttentionLimits.LimitsForAttention()
                .Select(r => new AttentionLimit(r.Contexts, r.Bytes)).Single();
    }
}

internal sealed record LimitAttentionCommand(long Contexts, long Bytes)
    : ICommand<AttentionLimit>;

internal sealed class LimitAttentionHandler(
    SqliteWriteContext writer,
    ConversationAttention ledger)
    : CommandHandler<LimitAttentionCommand, AttentionLimit>
{
    /// <inheritdoc />
    protected override AttentionLimit Execute(LimitAttentionCommand message)
    {
        if (message.Contexts is < 0 or > int.MaxValue || message.Bytes is < 4096 or > 16777216)
            throw new ApiError(422, "invalid_attention_limit");
        writer.Conversation.AttentionLimits.UpdateLimitAttention(message.Contexts, message.Bytes);
        ledger.FitAttention(null);
        ledger.Journal.CapacityChanged();
        return writer.Queries.Get<LimitsForAttentionQuery, AttentionLimit>(
            new LimitsForAttentionQuery()).Value;
    }
}

internal sealed record FocusConversationCommand(
    string Thread,
    string Id,
    string Objective)
    : ICommand<object>;

internal sealed class FocusConversationHandler(SqliteWriteContext writer)
    : CommandHandler<FocusConversationCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(FocusConversationCommand message)
    {
        string thread = message.Thread;
        string id = message.Id;
        writer.Conversation.FocusRoutes.InsertFocusConversation(thread, id, message.Objective);
        return new { conversationId = thread, contextId = id };
    }
}

internal sealed record HasExplicitRouteQuery(string EventId)
    : IQuery<bool>;

internal sealed class HasExplicitRouteHandler(SqliteWriteContext writer)
    : QueryHandler<HasExplicitRouteQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(HasExplicitRouteQuery message)
    {
        string eventId = message.EventId;
        lock (writer.Sync)
            return writer.Conversation.FocusPins.ReadHasExplicitRoute(eventId) != null;
    }
}

internal sealed record PreviousSubjectQuery(string Thread)
    : IQuery<string?>;

internal sealed class PreviousSubjectHandler(SqliteWriteContext writer)
    : QueryHandler<PreviousSubjectQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(PreviousSubjectQuery message)
    {
        string thread = message.Thread;
        lock (writer.Sync)
            return writer.Conversation.FocusEpisodes.ReadPreviousSubject(thread) as string;
    }
}

internal sealed record SelectFocusCommand(
    BrainReceipt Item,
    string Id,
    string? Objective)
    : ICommand<bool>;

internal sealed class SelectFocusHandler(ConversationAttention ledger)
    : CommandHandler<SelectFocusCommand, bool>
{
    /// <inheritdoc />
    protected override bool Execute(SelectFocusCommand message)
    {
        return ledger.PinSelection(message.Item, message.Id, message.Objective);
    }
}

internal sealed record RouteFocusQuery(BrainReceipt Item)
    : IQuery<(string Id, string Objective)>;

internal sealed class RouteFocusHandler(SqliteWriteContext writer)
    : QueryHandler<RouteFocusQuery, (string Id, string Objective)>
{
    /// <inheritdoc />
    protected override (string Id, string Objective) Execute(RouteFocusQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
            return writer.Conversation.FocusPins.RouteFocus(item.EventId)
                .Select(r => (r.Focus, r.Objective)).Single();
    }
}

internal sealed record AttentionQuery(BrainReceipt Item, int Limit)
    : IQuery<object?>;

internal sealed class AttentionHandler(
    SqliteWriteContext writer,
    ConversationAttention ledger)
    : QueryHandler<AttentionQuery, object?>
{
    /// <inheritdoc />
    protected override object? Execute(AttentionQuery message)
    {
        lock (writer.Sync)
            return ledger.HasSubject(
                message.Item.EventId) ? ledger.ReadAttention(message.Item, message.Limit) : null;
    }
}

internal sealed record CompactFocusCommand(string Id, long Expected)
    : ICommand<List<Focus>>;

internal sealed class CompactFocusHandler(ConversationAttention ledger)
    : CommandHandler<CompactFocusCommand, List<Focus>>
{
    /// <inheritdoc />
    protected override List<Focus> Execute(CompactFocusCommand message)
    {
        ledger.VerifyReplacement(message.Id, message.Expected);
        if (!ledger.ReduceFocus(message.Id, true))
            throw new ApiError(409, "context_retired");
        ledger.VerifyDetailLimit();
        return ledger.WorkingContexts();
    }
}

internal sealed record FindSubjectsQuery(string Query, long Offset) : IQuery<object>;

internal sealed class FindSubjectsHandler(
    ConversationAttention ledger) : QueryHandler<FindSubjectsQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(FindSubjectsQuery request) =>
        ledger.FindSubjects(request.Query, request.Offset);
}

internal sealed record WorkingContextsQuery(
    long Offset = 0,
    long Limit = 64,
    string? Previous = null) : IQuery<List<Focus>>;

internal sealed class WorkingContextsHandler(
    ConversationAttention ledger) : QueryHandler<WorkingContextsQuery, List<Focus>>
{
    /// <inheritdoc />
    protected override List<Focus> Execute(WorkingContextsQuery request) =>
        ledger.WorkingContexts(request.Offset, request.Limit, request.Previous);
}
