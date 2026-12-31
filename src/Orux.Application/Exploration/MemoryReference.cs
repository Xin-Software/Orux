using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Application.Exploration;

// Resolve labels from the current destination. Never copy them into a stored edge.
internal sealed record MemoryReference(
    string Id,
    string Title,
    string Description,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Kind = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Created = null)
{
    internal static MemoryReference Document(StoredDocument doc, string? kind = null)
    {
        bool overview = doc.Name == PersonalLearning.OverviewType;
        string title = Text(doc.Payload, overview ? "title" : "scope", doc.Name);
        string description = Text(doc.Payload, overview ? "description" : "finding", doc.Name);
        return new(doc.Id, Clip(title, 80), Clip(description, 160), kind, doc.Created);
    }

    internal static MemoryReference Exchange(Experience turn, string? kind = null) =>
        new(turn.Id, Clip(turn.Message, 80), Clip(turn.Reply, 160), kind);

    internal static MemoryReference Range(Experience[] turns)
    {
        if (turns.Length == 1)
            return Exchange(turns[0]);
        return new(
            $"experience:{turns[0].Sequence}:{turns[^1].Sequence}",
            $"{turns.Length} exchanges from {Clip(turns[0].Message, 56)}",
            $"Through {Clip(turns[^1].Message, 140)}");
    }

    internal static MemoryReference[] Children(Experience[] turns)
    {
        if (turns.Length <= 4)
            return turns.Select(t => Exchange(t)).ToArray();
        int split = turns.Length / 2;
        return [Range(turns[..split]), Range(turns[split..])];
    }

    internal object Present() =>
        ExperienceWindows.IndexPolicy == "pointers" ? new { Id, Kind, Created } : this;

    private static string Text(JsonElement data, string key, string fallback) =>
        data.ValueKind == JsonValueKind.Object && data.TryGetProperty(key, out JsonElement value)
            && value.ValueKind == JsonValueKind.String ? value.GetString()! : fallback;

    private static string Clip(string text, int size) =>
        string.Concat(text.EnumerateRunes().Take(size));
}
