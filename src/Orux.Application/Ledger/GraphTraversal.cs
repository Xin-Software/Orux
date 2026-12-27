using System.Text.Json;
using static Orux.Application.Ledger.ConversationAttention;

namespace Orux.Application.Ledger;

/// <summary>Provides memory recall index operations.</summary>
public sealed partial class MemoryRecallIndex
{
    internal sealed record Relationship(string From, string Kind, string To, string Origin);

    internal sealed record Neighbour(Exchange Turn, string Kind, string Origin);

    internal List<Exchange> ExpandExchanges(
        string thread,
        string? route,
        List<Exchange> seeds,
        int limit)
    {
        // Give a correction priority over a lexical echo. A second hop can revise it again.
        var matches = seeds.ToDictionary(t => t.Sequence);
        var adjacent = new List<Exchange>();
        var priority = new List<Exchange>();
        foreach (Exchange seed in seeds)
        {
            List<Neighbour> next = Neighbours(thread, route, seed.Sequence);
            foreach (Neighbour n in next)
            {
                adjacent.Add(n.Turn);
                if (n.Kind != "supersedes")
                    continue;
                Exchange newer = seed.Sequence > n.Turn.Sequence ? seed : n.Turn;
                Exchange older = newer == seed ? n.Turn : seed;
                Exchange latest = LatestCorrection(thread, route, newer);
                priority.Add(latest);
                priority.Add(older);
                priority.Add(newer);
            }
        }
        return priority.Concat(seeds.Take(1)).Concat(adjacent).Concat(seeds)
            .DistinctBy(t => t.Sequence).Take(limit)
            .Select(t => matches.GetValueOrDefault(t.Sequence, t)).ToList();
    }

    private Exchange LatestCorrection(string thread, string? route, Exchange turn)
    {
        // Strictly increasing sequence prevents cycles. Stop expansion at a bounded depth.
        for (int depth = 0;
            depth < 3;
            depth++)
        {
            Neighbour? next = Neighbours(thread, route, turn.Sequence)
                .FirstOrDefault(n => n.Kind == "supersedes" && n.Turn.Sequence > turn.Sequence);
            if (next == null)
                break;
            turn = next.Turn;
        }
        return turn;
    }

    internal List<Neighbour> Neighbours(string thread, string? route, long seq) =>
        writer.Conversation.DialogueTurns.Neighbours(thread, route, seq)
            .Select(r => new Neighbour(ReadExchange(r), r.Kind, r.Origin)).ToList();

    internal List<Relationship> ExchangeEdges(Exchange[] turns)
    {
        var edges = new List<Relationship>();
        if (turns.Length == 0)
            return edges;
        // Both endpoints must be in the final evidence selection.
        ILookup<string, Relationship> selected = writer.Relationship.ExchangeLinks.ExchangeEdges(
                                JsonSerializer.Serialize(turns
                                    .Select(t =>
                                        t.Sequence)))
                                            .Select(r =>
                                                new Relationship(
                                                    r.Source,
                                                    r.Kind,
                                                    r.Target,
                                                    r.Origin))
                                        .ToList().ToLookup(edge => edge.From);
        foreach (Exchange turn in turns)
        {
            string id = "event:" + turn.EventId;
            edges.AddRange(selected[id]);
            edges.AddRange(SourceEdges(id, turn.EventId));
        }
        return edges;
    }

    // Resolve existing records on read. A source link conveys identity, never authority.
    private List<Relationship> SourceEdges(string id, string eventId) =>
        writer.Conversation.FocusEpisodes.SourceEdges(eventId)
            .Select(r => new Relationship(id, r.Kind, r.Target, "record")).ToList();
}
