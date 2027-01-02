using static Orux.Application.Conversations.FocusSelection;
using static Orux.Application.Conversations.FocusHistory;
using static Orux.Application.Recall.DialogueIndex;

namespace Orux.Application.Conversations;

internal sealed class ConversationAttentionReader(
    IConversationReader conversationData,
    IPromiseReader promiseData,
    ILedgerSynchronization synchronization)
{
    internal AttentionLimit Limits() =>
        conversationData.LimitsForAttention()
            .Select(r => new AttentionLimit(r.Contexts, r.Bytes)).Single();

    // Measure age within this route. Reading a cue never reinforces it.
    internal long? RelatedSequence(
        string thread,
        string? route,
        string query,
        long before,
        int skip)
    {
        HashSet<string> terms = Anchors(query);
        if (terms.Count < 2)
            return null;
        return conversationData.ActivateDialogue(thread, route, before)
            .Select((turn, age) => new
            {
                turn.Seq,
                Strength = Math.Min(6, Anchors(turn.Message).Count(terms.Contains)) * 16 - age,
            })
            .Skip(skip).Where(turn => turn.Strength > 16).MaxBy(turn => turn.Strength)?.Seq;
    }

    internal HistoryPage NewSubject(string id, BrainReceipt? item)
    {
        if (item == null || !SelectedSubject(item, id))
            throw new ApiError(404, "unknown_context");
        long revision = conversationData.GetRevisionById(id) ?? 0;
        string objective = conversationData.Focus(item).Objective;
        return new(id, objective, revision, "new", "", [], false);
    }

    internal bool SelectedSubject(BrainReceipt item, string id) =>
        conversationData.IsSelectedSubject(item.EventId, id, item.RunId);

    internal Subject? Origin(string? key, string thread)
    {
        if (key == null)
            return null;
        return conversationData.Origin(key, thread).Select(row => new Subject(
            row.Event,
            row.Source,
            row.Focus,
            row.Objective,
            row.Archived)).SingleOrDefault();
    }

    internal bool HasSubject(string eventId) =>
        conversationData.GetFocusByEvent(eventId) is string;

    // Surface older work outside the recent page. Age is a cue, never a retirement decision.
    internal List<OlderSubjectsProjection> OlderSubjects(string? previous) =>
        conversationData.OlderSubjects(previous, RecentSubjects);

    internal List<Focus> WorkingContexts(
        long offset = 0,
        long limit = 64,
        string? previous = null)
    {
        if (offset < 0 || limit is < 1 or > 64)
            throw new ApiError(422, "invalid_context_page");
        lock (synchronization.Sync)
            return conversationData.WorkingContexts(limit, offset, previous)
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

    internal SubjectPage FindSubjects(string query, long offset)
    {
        if (query.Length > 256 || offset < 0)
            throw new ApiError(422, "invalid_context_search");
        lock (synchronization.Sync)
        {
            List<FindSubjectsProjection> rows = conversationData.FindSubjects(query, offset);
            return new(rows.Take(12).ToArray(), rows.Count > 12);
        }
    }

    internal List<AccessPoint> Accesses(string id) =>
        conversationData.Accesses(id)
            .Select(r => new AccessPoint(r.Seq, r.Event, r.Accessed)).ToList();

    internal List<string> Responsibilities(string id) =>
        promiseData.Responsibilities(id);

    internal AttentionView ReadAttention(BrainReceipt item, int limit)
    {
        (string id, string objective) = conversationData.Focus(item);
        string cue = limit == 0 ? "" : conversationData.ReadAttentionWorkingMemory(id)
            ?? "";
        IEnumerable<FocusTurn> history =
            conversationData.ReadAttentionFocusEpisodes(id, limit)
                .Select(r => new FocusTurn(r.Event, r.Message, r.Reply));
        return new(id, objective, cue, RecentTurns(history));
    }
}
