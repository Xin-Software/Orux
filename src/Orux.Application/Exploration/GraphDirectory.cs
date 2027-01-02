using System.Text.RegularExpressions;

namespace Orux.Application.Exploration;

internal static class GraphDirectory
{
    private static readonly HashSet<string> Noise =
    [
        "the", "what", "with", "which", "that", "and", "reply", "only", "unknown",
        "number", "unavailable", "for", "should", "use", "was", "this", "from",
    ];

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

    // Older revisions stored only the first 4,096 runes. Keep their revision history intact.
    internal static GraphMemory Restore(IConversationReader reader, GraphMemory node)
    {
        if (!node.IsOriginal() || node.Body.Content.EnumerateRunes().Take(4097).Count() != 4096)
            return node;
        long sequence = node.Sources[0];
        ExperienceProjection turn = reader.ExperiencePage(null, sequence, sequence, 1)
            .SingleOrDefault() ?? throw new ApiError(422, "source_unavailable");
        MemoryBody body = MemoryBody.FromExchange(turn.Message, turn.Reply, turn.Tools);
        return node with { Body = node.Body with { Content = body.Content } };
    }

    internal static object Describe(IGraphReader graph, GraphMemory node, long ceiling)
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
            node.Created,
            node.Updated,
            node.Protected,
            links,
        };
    }
}
