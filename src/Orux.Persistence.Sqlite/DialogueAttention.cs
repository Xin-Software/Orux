using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private sealed record DialogueMatch(long Seq, string EventId, string Message, int Strength);

    // Measure age within this route. Reading a cue never reinforces it.
    private DialogueMatch? ActivateDialogue(
        string thread,
        string? route,
        string query,
        long? before,
        int skip
    )
    {
        HashSet<string> terms = Anchors(query);
        if (terms.Count < 2)
            return null;
        var turns = writer.Rows(
            $"""
            SELECT d.seq,d.event,substr(b.message,1,384),
                EXISTS(SELECT 1 FROM exchange_links l
                       WHERE l.active AND (l.newer=d.seq OR l.older=d.seq))
            FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE {EligibleDialogue} AND d.seq<$2 ORDER BY d.seq DESC LIMIT 64
            """,
            r => new
            {
                Seq = r.GetInt64(0),
                Id = r.GetString(1),
                Message = r.GetString(2),
                Linked = r.GetBoolean(3),
            },
            thread,
            route,
            before ?? long.MaxValue
        );
        return turns.Select(
            (t, age) => new DialogueMatch(
                t.Seq,
                t.Id,
                t.Message,
                before == null && !t.Linked
                    ? 0 : Math.Min(6, Anchors(t.Message).Count(terms.Contains)) * 16 - age
            )
        ).Skip(skip).Where(a => a.Strength > 16).MaxBy(a => a.Strength);
    }

    internal object? DialogueAttention(BrainReceipt item, BrainSettings settings)
    {
        if (settings.RecallLimit == 0 || !IsOperatorEvent(item.EventId))
            return null;
        lock (writer.Sync)
        {
            string? route = HasExplicitRoute(item.EventId) ? RouteFocus(item).Item1 : null;
            DialogueMatch? seed = ActivateDialogue(
                item.ConversationId,
                route,
                item.Text,
                null,
                settings.HistoryLimit
            );
            if (seed == null)
                return null;
            return LinkCue(item.ConversationId, route, seed);
        }
    }

    private object? LinkCue(string thread, string? route, DialogueMatch seed)
    {
        for (int depth = 0; depth < 4; depth++)
        {
            Neighbour? link = Neighbours(thread, route, seed.Seq)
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
                    seed.Strength
                );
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
