using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class ContextRequests(
    AttentionCommands focus,
    MemoryQueries memories,
    CoordinationRequests coordination)
{
    internal object Contexts(string method, JsonElement data)
    {
        switch (method)
        {
            case "brain/relationship-history":
                Fields.Object(data, "newer", "older", "before");
                return memories.RelationshipHistory(
                    Fields.Key(BrainFields.Required(data, "newer", 128)),
                    Fields.Key(BrainFields.Required(data, "older", 128)),
                    Fields.Number(data, "before", long.MaxValue));
            case "brain/associate":
                Fields.Object(data, "newer", "older", "kind", "active");
                if (!data.TryGetProperty("active", out JsonElement active)
                    || active.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new ApiError(422, "invalid_relationship");
                return memories.Associate(
                    Fields.Key(BrainFields.Required(data, "newer", 128)),
                    Fields.Key(BrainFields.Required(data, "older", 128)),
                    BrainFields.Required(data, "kind", 32),
                    active.GetBoolean());
            case "brain/contexts":
                Fields.Object(data, "offset", "limit");
                return focus.WorkingContexts(
                    Fields.Number(data, "offset", 0),
                    Fields.Number(data, "limit", 64));
            case "brain/limits":
                Fields.Object(data, "contexts", "detailBytes");
                return focus.LimitAttention(
                    Fields.Number(data, "contexts", -1),
                    Fields.Number(data, "detailBytes", -1));
            case "brain/focus":
                Fields.Object(data, "conversationId", "contextId", "objective");
                return focus.FocusConversation(
                    Fields.Key(BrainFields.Required(data, "conversationId", 128)),
                    Fields.Key(BrainFields.Required(data, "contextId", 128)),
                    BrainFields.Required(data, "objective", 256));
            case "brain/context-history":
                Fields.Object(data, "contextId", "after", "archive");
                return focus.ContextHistory(
                    Fields.Key(BrainFields.Required(data, "contextId", 128)),
                    Fields.Number(data, "after", 0),
                    IncludeArchive(data));
            case "brain/replace":
                return ReplaceContext(data);
            case "brain/compact":
                Fields.Object(data, "contextId", "expectedRevision");
                return focus.CompactFocus(
                    Fields.Key(BrainFields.Required(data, "contextId", 128)),
                    Fields.Number(data, "expectedRevision", -1));
            default:
                return coordination.Coordination(method, data);
        }
    }

    private static bool IncludeArchive(JsonElement data)
    {
        if (!data.TryGetProperty("archive", out JsonElement flag))
            return false;
        if (flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ApiError(422, "invalid_archive");
        return flag.GetBoolean();
    }

    private object ReplaceContext(JsonElement data)
    {
        Fields.Object(data, "contextId", "expectedRevision", "level", "summary", "events");
        if (!data.TryGetProperty("events", out JsonElement events)
            || events.ValueKind != JsonValueKind.Array || events.GetArrayLength() > 32
            || events.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.String))
            throw new ApiError(422, "invalid_checkpoint");
        return focus.ReviewFocus(
            new(
                Fields.Key(BrainFields.Required(data, "contextId", 128)),
                Fields.Number(data, "expectedRevision", -1),
                BrainFields.Required(data, "level", 16),
                Fields.Text(data, "summary", 4096) ?? throw new ApiError(422, "invalid_summary"),
                events.EnumerateArray().Select(e => e.GetString()!).ToArray()));
    }
}
