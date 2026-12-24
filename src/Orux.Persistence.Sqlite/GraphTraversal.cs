using System.Text.Json;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private sealed record Relationship(string From, string Kind, string To, string Origin);

    private sealed record Neighbour(Exchange Turn, string Kind, string Origin);

    private List<Exchange> ExpandExchanges(
        string thread,
        string? route,
        List<Exchange> seeds,
        int limit
    )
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
        for (int depth = 0; depth < 3; depth++)
        {
            Neighbour? next = Neighbours(thread, route, turn.Sequence)
                .FirstOrDefault(n => n.Kind == "supersedes" && n.Turn.Sequence > turn.Sequence);
            if (next == null)
                break;
            turn = next.Turn;
        }
        return turn;
    }

    private List<Neighbour> Neighbours(string thread, string? route, long seq) => writer.Rows(
        $"""
        SELECT d.seq,d.event,b.run,b.message,b.reply,0,l.kind,l.origin
        FROM exchange_links l JOIN dialogue_turns d
            ON d.seq=CASE WHEN l.newer=$2 THEN l.older ELSE l.newer END
        JOIN brain_inbox b USING(event)
        WHERE (l.newer=$2 OR l.older=$2) AND l.active AND {EligibleDialogue}
        ORDER BY l.kind='supersedes' DESC,l.origin='operator' DESC,d.seq DESC LIMIT 8
        """,
        r => new Neighbour(ReadExchange(r), r.GetString(6), r.GetString(7)),
        thread,
        route,
        seq
    );

    private List<Relationship> ExchangeEdges(Exchange[] turns)
    {
        var edges = new List<Relationship>();
        if (turns.Length == 0)
            return edges;
        // Both endpoints must be in the final evidence selection.
        ILookup<string, Relationship> selected = writer.Rows(
            """
            WITH selected AS (SELECT value FROM json_each($0))
            SELECT 'event:'||n.event,kind,'event:'||o.event,origin
            FROM exchange_links l
            JOIN dialogue_turns n ON n.seq=l.newer
            JOIN dialogue_turns o ON o.seq=l.older
            WHERE active AND newer IN selected AND older IN selected
            ORDER BY newer,older,kind
            """,
            r => new Relationship(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3)),
            JsonSerializer.Serialize(turns.Select(t => t.Sequence))
        ).ToLookup(edge => edge.From);
        foreach (Exchange turn in turns)
        {
            string id = "event:" + turn.EventId;
            edges.AddRange(selected[id]);
            edges.AddRange(SourceEdges(id, turn.EventId));
        }
        return edges;
    }

    // Resolve existing records on read. A source link conveys identity, never authority.
    private List<Relationship> SourceEdges(string id, string eventId) => writer.Rows(
        """
        SELECT 'inSubject','subject:'||focus FROM focus_episodes WHERE event=$0 AND archived=0
        UNION ALL SELECT 'partOf','task:'||task FROM task_events WHERE event=$0
        UNION ALL SELECT 'committed','promise:'||p.id FROM brain_origins o
            JOIN brain_promises p ON p.source=o.run WHERE o.event=$0 AND p.state!='released'
        UNION ALL SELECT 'originOf','work:'||f.work FROM brain_origins o
            JOIN followup_subjects f ON f.source=o.run WHERE o.event=$0 AND f.archived=0
        LIMIT 8
        """,
        r => new Relationship(id, r.GetString(0), r.GetString(1), "record"),
        eventId
    );
}
