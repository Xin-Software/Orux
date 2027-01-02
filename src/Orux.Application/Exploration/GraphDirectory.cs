using System.Text.RegularExpressions;

namespace Orux.Application.Exploration;

internal static class GraphDirectory
{
    private static readonly HashSet<string> Noise =
    [
        "the", "what", "with", "which", "that", "and", "reply", "only", "unknown",
        "number", "unavailable", "for", "should", "use", "was", "this", "from",
    ];

    internal static string[] Eligible(IGraphReader graph, List<ExperienceProjection> rows)
    {
        long now = DiscoveryEvents.DiscoveryTime;
        long ceiling = rows.Max(r => r.Seq);
        return rows.Select(r => $"m{r.Seq}")
            .Where(id => graph.Find(id, ceiling) is { } node && node.Id == id
                && node.Replaceable("", 1, now) && !graph.InUse(id))
            .ToArray();
    }

    internal static string Terms(string text) => string.Join(
        " OR ",
        Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}]{2,}")
            .Select(m => m.Value).Where(w => !Noise.Contains(w)).Distinct().Take(20)
            .Select(w => $"\"{w}\""));

    internal static object Card(GraphMemory node) => new
    {
        node.Id,
        node.Revision,
        node.Body.Title,
        node.Body.Description,
        node.Updated,
    };

    internal static object[] Starters(
        IGraphReader graph,
        string text,
        long ceiling) =>
        graph.Search(Terms(text), ceiling, 12)
            .Take(3).Select(Card).ToArray();

    internal static void Capture(
        IGraphStore store,
        IConversationReader reader,
        long sequence,
        string run,
        bool retain)
    {
        ExperienceProjection? turn = reader.ExperiencePage(null, sequence, sequence, 1)
            .SingleOrDefault();
        if (turn == null)
            return;
        string id = $"m{sequence}";
        long now = DiscoveryEvents.DiscoveryTime;
        string text = $"{turn.Message}\n{turn.Reply}\n{turn.Tools}";
        var body = new MemoryBody(
            Clip(turn.Message, 96),
            Clip(turn.Reply, 160),
            Clip(text, 4096));
        store.Save(new(id, 1, now, now, retain, [sequence], body));
        foreach (string key in store.Consulted(run))
        {
            if (store.Find(key, sequence) is { } target && target.Id != id)
                store.Connect(new(id, target.Id, "consultation", "consulted during work"));
        }
    }

    private static string Clip(string value, int size) =>
        string.Concat(value.EnumerateRunes().Take(size));

    internal static object Full(IGraphReader graph, GraphMemory node, long ceiling)
    {
        var links = new List<object>();
        HashSet<string> seen = [node.Id];
        IEnumerable<MemoryArc> arcs = graph
            .Neighbours(node.Id, ceiling).Where(e => e.Source == node.Id)
                .Select(e => new MemoryArc(e.Target, e.Label));
        foreach (MemoryArc arc in arcs)
        {
            GraphMemory? target = graph.Find(arc.Id, ceiling);
            if (target == null || !seen.Add(target.Id))
                continue;
            links.Add(new
            {
                target.Id,
                target.Body.Title,
                target.Body.Description,
                relationship = arc.Description,
            });
        }
        return new
        {
            node.Id,
            node.Revision,
            node.Body.Title,
            node.Body.Description,
            node.Body.Content,
            node.Created,
            node.Updated,
            node.Protected,
            links,
        };
    }
}
