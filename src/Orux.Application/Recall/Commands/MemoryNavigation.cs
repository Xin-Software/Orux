using System.Text.Json;

namespace Orux.Application.Recall.Commands;

internal sealed class MemoryNavigation(
    IGraphStore graph,
    IConversationReader conversations,
    string run,
    long ceiling)
{
    private readonly List<GraphMemory> delivered = [];
    private readonly Dictionary<string, long> seen = graph.Reads(run);

    internal string Execute(GraphOperationCommand command, JsonElement input, int limit)
    {
        object result = command.Method switch
        {
            "directory" => Directory(input),
            "search_memory" => Search(input, command.Operation, Math.Min(limit, 3)),
            "memory_tree" => Tree(input, command.Operation),
            "read_memory" => Read(input, command.Operation),
            _ => throw new ApiError(422, "invalid_memory"),
        };
        string text = JsonSerializer.Serialize(result, JsonSerializerOptions.Web);
        string digest = RecallTracking.RecallDigest(text);
        foreach (GraphMemory node in delivered)
            graph.Track(run, command.Operation, digest, node);
        return text;
    }

    private bool Directory(JsonElement input)
    {
        // The provider budget can displace additional turns after orientation.
        string[] keys = input.GetProperty("addresses").EnumerateArray()
            .Select(id => id.GetString()!).ToArray();
        if (keys.Length > 0)
            graph.ExposeRecent(run, keys);
        if (input.TryGetProperty("compacted", out JsonElement compacted)
            && compacted.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonElement key in compacted.GetProperty("memories").EnumerateArray())
            {
                if (graph.Find(key.GetString()!, ceiling) != null)
                    graph.Expose(run, key.GetString()!);
            }
        }
        return true;
    }

    private object Search(JsonElement input, string operation, int limit)
    {
        string query = Fields.Text(input, "query", 1024)
            ?? throw new ApiError(422, "invalid_query");
        long cursor = Fields.Number(input, "cursor", 0);
        if (cursor > int.MaxValue - limit)
            throw new ApiError(422, "invalid_cursor");
        if (string.IsNullOrWhiteSpace(query) || query.Contains('\0') || InvalidNesting(query))
            return InvalidQuery("Use nonempty text, no NUL and balanced groups up to depth 16.");
        List<GraphMemory> page;
        try
        {
            page = graph.Search(query, ceiling, limit + 1, (int)cursor);
        }
        catch (FormatException)
        {
            return InvalidQuery(
                "Check FTS5 syntax. Quote punctuation, use uppercase AND, OR, NOT and " +
                "explicit operators beside groups. Example: Orchid AND (budget OR cost).");
        }
        object[] cards = page.Take(limit).Select(Preview).ToArray();
        graph.Access(run, operation, "search_memory", cards.Length);
        return new { cards, nextCursor = page.Count > limit ? cursor + limit : (long?)null };
    }

    private static object InvalidQuery(string hint) => new { error = "invalid_fts5_query", hint };

    // FTS5 doubles embedded quotes. Each pair leaves the quoted state unchanged.
    private static bool InvalidNesting(string query)
    {
        bool quoted = false;
        int depth = 0;
        foreach (char token in query)
        {
            if (token == '"')
                quoted = !quoted;
            if (quoted)
                continue;
            if (token == '(')
                depth++;
            if (token == ')')
                depth--;
            if (depth is < 0 or > 16)
                return true;
        }
        return depth != 0;
    }

    private object Preview(GraphMemory node)
    {
        graph.Expose(run, node.Id);
        return new
        {
            node.Id,
            node.Body.Title,
            node.Body.Description,
            visited = seen.GetValueOrDefault(node.Id) == node.Revision,
        };
    }

    private object Read(JsonElement input, string operation)
    {
        if (!input.TryGetProperty("ids", out JsonElement ids)
            || ids.ValueKind != JsonValueKind.Array || ids.GetArrayLength() is < 1 or > 4)
            throw new ApiError(422, "use_one_to_four_known_ids");
        GraphMemory[] nodes = ids.EnumerateArray().Select(Resolve).DistinctBy(n => n.Id).ToArray();
        if (input.TryGetProperty("sourceOffset", out JsonElement offset))
        {
            if (nodes.Length != 1 || offset.ValueKind != JsonValueKind.Number
                || !offset.TryGetInt32(out int start) || start < 0)
                throw new ApiError(422, "invalid_source_offset");
            return SourcePage(nodes[0], start, operation);
        }
        bool refresh = input.TryGetProperty("refresh", out JsonElement flag)
            && flag.ValueKind == JsonValueKind.True;
        List<GraphMemory> fresh = [];
        List<string> previous = [];
        foreach (GraphMemory node in nodes)
        {
            if (!refresh && graph.Present(run, node))
                previous.Add(node.Id);
            else
                fresh.Add(node);
            seen[node.Id] = node.Revision;
            graph.Expose(run, node.Id);
            graph.Read(run, node);
        }
        graph.Access(run, operation, "read_memory", fresh.Count);
        return new { documents = fresh.Select(Document).ToArray(), alreadyInContext = previous };
    }

    // Read original evidence only while its unmodified graph node is still visible.
    // A page is not a full revision read and cannot grant an edit receipt.
    private object SourcePage(GraphMemory node, int start, string operation)
    {
        if (node.Sources is not [long sequence] || node.Id != $"m{sequence}"
            || node.Revision != 1 || sequence > ceiling)
            throw new ApiError(422, "source_unavailable");
        ExperienceProjection? row = conversations.ExperiencePage(null, sequence, sequence, 1)
            .SingleOrDefault();
        if (row == null)
            throw new ApiError(422, "source_unavailable");
        string text = $"{row.Message}\n{row.Tools}\n{row.Reply}";
        const int size = 2048;
        string page = string.Concat(text.EnumerateRunes().Skip(start).Take(size + 1));
        if (page.Length == 0)
            throw new ApiError(422, "invalid_source_offset");
        bool more = page.EnumerateRunes().Count() > size;
        graph.Access(run, operation, "read_memory", 1);
        return new
        {
            node.Id,
            source = string.Concat(page.EnumerateRunes().Take(size)),
            nextSourceOffset = more ? start + size : (int?)null,
        };
    }

    private GraphMemory Resolve(JsonElement key)
    {
        if (key.ValueKind == JsonValueKind.String && key.GetString() is { Length: <= 80 } id
            && graph.Known(run, id) && graph.Find(id, ceiling) is { } node)
            return node;
        throw new ApiError(422, "use_known_memory_ids");
    }

    private object Tree(JsonElement input, string operation)
    {
        long depth = Fields.Number(input, "maxDepth", -1);
        long cursor = Fields.Number(input, "cursor", 0);
        if (depth is < 0 or > 4 || cursor > int.MaxValue
            || !input.TryGetProperty("id", out JsonElement id))
            throw new ApiError(422, "invalid_memory_tree");
        GraphMemory root = Resolve(id);
        List<Branch> nodes = [];
        long? nextCursor = null;
        // Leave room for instructions and dialogue. The workflow carries the JSON as a string.
        int remaining = Math.Min(Capacity.Current.ToolBytes, Capacity.Current.RequestBytes / 2);
        string envelope = JsonSerializer.Serialize(new { nodes, nextCursor = long.MaxValue });
        remaining -= Capacity.SerializedSize(envelope);
        foreach (Branch entry in Traverse(root, depth).Skip((int)cursor))
        {
            string json = JsonSerializer.Serialize(entry, JsonSerializerOptions.Web);
            // Replace two string delimiters with one array separator.
            remaining -= Capacity.SerializedSize(json) - 1;
            if (remaining < 0)
            {
                if (nodes.Count == 0)
                    throw new ApiError(422, "memory_summary_too_large");
                nextCursor = cursor + nodes.Count;
                break;
            }
            nodes.Add(entry);
        }
        HashSet<string> addresses = [];
        foreach (Branch node in nodes)
        {
            addresses.Add(node.Id);
            if (node.ParentId != null)
                addresses.Add(node.ParentId);
        }
        graph.ExposeRecent(run, [.. addresses]);
        graph.Access(run, operation, "memory_tree", nodes.Count);
        return new { nodes, nextCursor };
    }

    private sealed record Branch(
        string Id,
        string Title,
        string Description,
        int Depth,
        string? ParentId = null,
        string? Direction = null,
        string? Kind = null,
        string? Relationship = null);

    // Breadth-first traversal gives each visible memory its shortest distance from the root.
    private IEnumerable<Branch> Traverse(GraphMemory root, long maxDepth)
    {
        HashSet<string> emitted = [root.Id];
        yield return new(root.Id, root.Body.Title, root.Body.Description, 0);
        var queue = new Queue<(string Id, int Depth)>();
        queue.Enqueue((root.Id, 0));
        while (queue.TryDequeue(out (string Id, int Depth) parent))
        {
            if (parent.Depth >= maxDepth)
                yield break;
            foreach (MemoryNeighbour child in graph.NeighbourSummaries(parent.Id, ceiling))
            {
                if (!emitted.Add(child.Id))
                    continue;
                yield return new(
                    child.Id,
                    child.Title,
                    child.Description,
                    parent.Depth + 1,
                    parent.Id,
                    child.Direction,
                    child.Kind,
                    child.Relationship);
                queue.Enqueue((child.Id, parent.Depth + 1));
            }
        }
    }

    private object Document(GraphMemory node)
    {
        delivered.Add(node);
        List<object> links = [];
        HashSet<string> emitted = [node.Id];
        foreach (MemoryRelationship edge in graph.Neighbours(node.Id, ceiling))
        {
            bool forward = edge.Source == node.Id;
            string other = forward ? edge.Target : edge.Source;
            if (!emitted.Add(other) || graph.Find(other, ceiling) is not { } target)
                continue;
            graph.Expose(run, target.Id);
            links.Add(new
            {
                target.Id,
                target.Body.Title,
                target.Body.Description,
                visited = seen.GetValueOrDefault(target.Id) == target.Revision,
                direction = forward ? "out" : "in",
                relationship = edge.Label,
                edge.Kind,
            });
        }
        return new
        {
            node.Id,
            node.Revision,
            node.Body.Title,
            node.Body.Description,
            node.Body.Content,
            node.Updated,
            links,
        };
    }
}
