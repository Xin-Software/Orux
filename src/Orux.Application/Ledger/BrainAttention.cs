using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

public sealed partial class ConversationAttention
{
    /// <summary>Carries attention limit data.</summary>
    public sealed record AttentionLimit(long Contexts, long DetailBytes);
    private sealed record Episode(string EventId, string Message, string Reply);
    /// <summary>Carries access point data.</summary>
    public sealed record AccessPoint(long Seq, string EventId, string? At);
    /// <summary>Carries focus data.</summary>
    public sealed record Focus(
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

    /// <summary>Selects the conversation in focus.</summary>
    public object FocusConversation(string thread, string id, string objective)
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
