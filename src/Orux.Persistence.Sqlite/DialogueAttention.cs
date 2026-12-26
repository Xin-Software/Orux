using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.MemoryRecallIndex;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ConversationAttention
{
    internal sealed record DialogueMatch(long Seq, string EventId, string Message, int Strength);

    // Measure age within this route. Reading a cue never reinforces it.
    internal DialogueMatch? ActivateDialogue(
        string thread,
        string? route,
        string query,
        long? before,
        int skip)
    {
        HashSet<string> terms = Anchors(query);
        if (terms.Count < 2)
            return null;
        var turns = writer.Conversation.DialogueTurns.ActivateDialogue(
                        thread,
                        route,
                        before ?? long.MaxValue).Select(r => new
                        {
                            Seq = r.Seq,
                            Id = r.Event,
                            Message = r.Message,
                            Linked = r.Linked,
                        }).ToList();
        return turns.Select(
            (t, age) => new DialogueMatch(
                t.Seq,
                t.Id,
                t.Message,
                before == null && !t.Linked
                    ? 0 : Math.Min(6, Anchors(t.Message).Count(terms.Contains)) * 16 - age)).Skip(
                        skip).Where(a => a.Strength > 16).MaxBy(a => a.Strength);
    }

    internal object? DialogueAttention(BrainReceipt item, BrainSettings settings)
    {
        if (settings.RecallLimit == 0 || !IsOperatorEvent(item.EventId))
            return null;
        lock (writer.Sync)
        {
            string? route = Conversation.Route(item.EventId);
            DialogueMatch? seed = ActivateDialogue(
                item.ConversationId,
                route,
                item.Text,
                null,
                settings.HistoryLimit);
            if (seed == null)
                return null;
            return LinkCue(item.ConversationId, route, seed);
        }
    }

    private object? LinkCue(string thread, string? route, DialogueMatch seed)
    {
        for (int depth = 0;
            depth < 4;
            depth++)
        {
            Neighbour? link = Memory.Neighbours(thread, route, seed.Seq)
                .OrderByDescending(n => n.Kind == "supersedes" && n.Turn.Sequence > seed.Seq)
                .FirstOrDefault();
            if (link == null)
                return null;
            bool newer = link.Turn.Sequence > seed.Seq;
            if (newer && link.Kind == "supersedes")
            {
                seed = new(
                    link.Turn.Sequence,
                    link.Turn.EventId,
                    link.Turn.Message,
                    seed.Strength);
                continue;
            }
            return new
            {
                seed.Strength,
                from = newer ? link.Turn.EventId : seed.EventId,
                to = newer ? seed.EventId : link.Turn.EventId,
                link.Kind,
                link.Origin,
                source = Excerpt(newer ? link.Turn.Message : seed.Message, 192),
            };
        }
        return null;
    }
}

internal sealed record DialogueAttentionQuery(
    BrainReceipt Item,
    BrainSettings Settings) : IQuery<object?>;

internal sealed class DialogueAttentionHandler(
    ConversationAttention ledger) : QueryHandler<DialogueAttentionQuery, object?>
{
    /// <inheritdoc />
    protected override object? Execute(DialogueAttentionQuery request) =>
        ledger.DialogueAttention(request.Item, request.Settings);
}
