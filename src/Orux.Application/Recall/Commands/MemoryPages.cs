using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Orux.Application.Recall.Commands;

// The workflow embeds the result as a JSON string. Measure both layers, including escapes.
internal sealed record MemoryPages(
    JsonObject[] Documents,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    List<string>? AlreadyInContext)
{
    internal static int Budget =>
        Math.Min(Capacity.Current.ToolBytes, Capacity.Current.RequestBytes / 2);

    internal static MemoryPages Build(
        IReadOnlyList<GraphMemory> nodes,
        string? cursor,
        Func<GraphMemory, object> describe,
        int budget,
        List<string>? alreadyInContext = null)
    {
        int start = Start(nodes, cursor);
        JsonObject[] documents = nodes.Select(node =>
            JsonSerializer.SerializeToNode(describe(node), JsonSerializerOptions.Web)!.AsObject())
            .ToArray();
        var result = new MemoryPages(documents, alreadyInContext);
        JsonArray[] links = documents.Select(Prepare).ToArray();
        int remaining = budget - Size(result);
        // Long titles can leave no room for even one escaped rune and its cursor.
        if (remaining < nodes.Count * 128)
        {
            foreach (JsonObject document in documents)
            {
                document.Remove("title");
                document.Remove("description");
            }
            remaining = budget - Size(result);
        }
        if (remaining < 0)
            throw new ApiError(422, "memory_metadata_too_large");
        // Spend spare capacity on larger documents after the smaller ones fit.
        int count = nodes.Count;
        foreach (int i in Enumerable.Range(0, count).OrderBy(i => ContentSize(nodes[i], budget)))
        {
            remaining -= Fill(documents[i], nodes[i], start, remaining / count);
            count--;
        }
        for (int i = 0; i < documents.Length; i++)
            remaining -= AddLinks(documents[i], links[i], remaining);
        return result;
    }

    internal IEnumerable<MemoryRange> Ranges(IReadOnlyList<GraphMemory> nodes, string? cursor)
    {
        int start = Start(nodes, cursor);
        for (int i = 0; i < nodes.Count; i++)
        {
            GraphMemory node = nodes[i];
            int end = start + Documents[i]["content"]!.GetValue<string>().Length;
            yield return new(node.Id, node.Revision, start, end, node.Body.Content.Length);
        }
    }

    internal string Track(
        IGraphStore graph,
        GraphOperationCommand command,
        IReadOnlyList<GraphMemory> nodes,
        string? cursor)
    {
        string text = JsonSerializer.Serialize(this, JsonSerializerOptions.Web);
        string digest = RecallTracking.RecallDigest(text);
        foreach (MemoryRange page in Ranges(nodes, cursor))
            graph.Track(command.Run, command.Operation, digest, page);
        return text;
    }

    private static int ContentSize(GraphMemory node, int budget) =>
        node.Body.Content.Length > budget ? int.MaxValue : Size(node.Body.Content);

    private static JsonArray Prepare(JsonObject document)
    {
        JsonArray links = document["links"]!.AsArray();
        document["links"] = new JsonArray();
        if (links.Count > 0)
            document["linksTruncated"] = true;
        document["content"] = "";
        document["nextCursor"] = null;
        return links;
    }

    private static int Start(IReadOnlyList<GraphMemory> nodes, string? cursor)
    {
        if (cursor == null)
            return 0;
        if (nodes.Count != 1)
            throw new ApiError(422, "invalid_cursor");
        GraphMemory node = nodes[0];
        string prefix = $"{node.Id}:{node.Revision}:";
        if (!cursor.StartsWith(prefix, StringComparison.Ordinal))
            throw new ApiError(422, "invalid_cursor");
        if (!int.TryParse(cursor.AsSpan(prefix.Length), out int start)
            || start <= 0 || start >= node.Body.Content.Length
            || char.IsLowSurrogate(node.Body.Content[start]))
            throw new ApiError(422, "invalid_cursor");
        return start;
    }

    private static int Fill(JsonObject document, GraphMemory node, int start, int bytes)
    {
        string text = node.Body.Content;
        int initial = Size(document);
        int low = start;
        int high = start + Math.Min(text.Length - start, bytes);
        if (high == text.Length && SetPage(high) <= bytes)
            return Size(document) - initial;
        while (low < high)
        {
            int mid = low + ((high - low + 1) / 2);
            if (char.IsLowSurrogate(text[mid - 1]))
                mid--;
            int end = char.IsHighSurrogate(text[mid - 1]) ? mid + 1 : mid;
            if (SetPage(end) <= bytes)
                low = end;
            else
                high = mid - 1;
        }
        if (low == start)
            throw new ApiError(422, "memory_page_too_small");
        return SetPage(low);

        int SetPage(int end)
        {
            document["content"] = text[start..end];
            document["nextCursor"] = end == text.Length ? null : $"{node.Id}:{node.Revision}:{end}";
            return Size(document) - initial;
        }
    }

    private static int AddLinks(JsonObject document, JsonArray links, int bytes)
    {
        JsonArray included = document["links"]!.AsArray();
        int used = 0;
        foreach (JsonNode? link in links)
        {
            int cost = Size(link) - 2 + (included.Count == 0 ? 0 : 1);
            if (used + cost > bytes)
                return used;
            included.Add(link!.DeepClone());
            used += cost;
        }
        document.Remove("linksTruncated");
        return used;
    }

    private static int Size(object? value) =>
        Capacity.SerializedSize(JsonSerializer.Serialize(value, JsonSerializerOptions.Web));
}
