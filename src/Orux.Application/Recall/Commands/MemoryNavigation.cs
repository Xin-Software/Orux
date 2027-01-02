using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orux.Application.Recall.Commands;

internal sealed class MemoryNavigation(
    IGraphStore graph,
    IConversationReader conversations,
    string run,
    long ceiling)
{
    private readonly Dictionary<string, long> seen = graph.Reads(run);

    internal string Execute(GraphOperationCommand command, JsonElement input)
    {
        if (command.Method == "read_memory")
            return Read(input, command);
        object result = command.Method switch
        {
            "directory" => Directory(input),
            "search_memory" => Search(input, command.Operation, 3),
            "memory_tree" => Tree(input, command.Operation),
            _ => throw new ApiError(422, "invalid_memory"),
        };
        return JsonSerializer.Serialize(result, JsonSerializerOptions.Web);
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

    private static string? CallId(JsonElement ids)
    {
        if (ids.GetArrayLength() != 1 || ids[0].ValueKind != JsonValueKind.String)
            return null;
        return ids[0].GetString() is { Length: <= 80 } id
            && id.Contains(ConversationCompaction.CallSeparator, StringComparison.Ordinal)
            ? id : null;
    }

    private string ReadCall(string id, string? cursor, GraphOperationCommand command)
    {
        string[] parts = id.Split(ConversationCompaction.CallSeparator);
        if (parts.Length != 2 || !int.TryParse(parts[1], out int index) || index < 1
            || graph.Call(run, parts[0], index - 1) is not string body)
            throw new ApiError(422, "use_known_memory_ids");
        var call = new GraphMemory(id, 1, 0, 0, true, [], new("Tool call", "Evidence", body));
        MemoryPages pages = MemoryPages.Build(
            [call],
            cursor,
            node => new { node.Id, node.Revision, links = Array.Empty<object>() },
            MemoryPages.Budget);
        graph.Access(run, command.Operation, "read_memory", 1);
        return JsonSerializer.Serialize(pages, JsonSerializerOptions.Web);
    }

    private string Read(JsonElement input, GraphOperationCommand command)
    {
        if (!input.TryGetProperty("ids", out JsonElement ids)
            || ids.ValueKind != JsonValueKind.Array || ids.GetArrayLength() is < 1 or > 4)
            throw new ApiError(422, "use_one_to_four_known_ids");
        if (CallId(ids) is string key)
            return ReadCall(key, Fields.Text(input, "cursor", 128), command);
        GraphMemory[] nodes = ids.EnumerateArray().Select(Resolve).DistinctBy(n => n.Id).ToArray();
        string? cursor = Fields.Text(input, "cursor", 128);
        bool refresh = input.TryGetProperty("refresh", out JsonElement flag)
            && flag.ValueKind == JsonValueKind.True;
        List<GraphMemory> fresh = [];
        List<string> previous = [];
        foreach (GraphMemory node in nodes)
        {
            if (cursor == null && !refresh && graph.Present(run, node))
                previous.Add(node.Id);
            else
                fresh.Add(GraphDirectory.Restore(conversations, node));
        }
        MemoryPages result = MemoryPages.Build(
            fresh,
            cursor,
            Document,
            MemoryPages.Budget,
            previous);
        foreach (JsonObject document in result.Documents)
        {
            graph.Expose(run, document["id"]!.GetValue<string>());
            foreach (JsonNode? link in document["links"]!.AsArray())
                graph.Expose(run, link!["id"]!.GetValue<string>());
        }
        graph.Access(run, command.Operation, "read_memory", fresh.Count);
        return result.Track(graph, command, fresh, cursor);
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
        int remaining = MemoryPages.Budget;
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
        List<object> links = [];
        HashSet<string> emitted = [node.Id];
        foreach (MemoryRelationship edge in graph.Neighbours(node.Id, ceiling))
        {
            bool forward = edge.Source == node.Id;
            string other = forward ? edge.Target : edge.Source;
            if (!emitted.Add(other) || graph.Find(other, ceiling) is not { } target)
                continue;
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
            node.Updated,
            links,
        };
    }
}
