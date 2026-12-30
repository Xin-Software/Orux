using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.MemoryRecallIndex;

namespace Orux.Application.Ledger;

/// <summary>Provides conversation attention operations.</summary>
public sealed partial class ConversationAttention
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
        var turns = conversationData.ActivateDialogue(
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

    object? IConversationAttentionProjection.DialogueAttention(
        BrainReceipt item,
        BrainSettings settings)
    {
        if (settings.RecallLimit == 0 || !IsOperatorEvent(item.EventId))
            return null;
        lock (synchronization.Sync)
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
