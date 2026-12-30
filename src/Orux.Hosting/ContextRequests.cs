using static Orux.Application.Conversations.FocusHistory;
using Orux.Application;
using System.Text.Json;
using Orux.Core;

namespace Orux.Hosting;

internal sealed class ContextRequests(
    ICommandBus commands,
    IQueryBus queries,
    CoordinationRequests coordination)
{
    internal object Contexts(string method, JsonElement data)
    {
        switch (method)
        {
            case "brain/relationship-history":
                Fields.Object(data, "newer", "older", "before");
                return queries.Get<RelationshipHistoryQuery, object>(
                    new RelationshipHistoryQuery(
                        Fields.Key(BrainFields.Required(data, "newer", 128)),
                        Fields.Key(BrainFields.Required(data, "older", 128)),
                        Fields.Number(data, "before", long.MaxValue))).Require();
            case "brain/associate":
                Fields.Object(data, "newer", "older", "kind", "active");
                if (!data.TryGetProperty("active", out JsonElement active)
                    || active.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new ApiError(422, "invalid_relationship");
                return commands.Send<AssociateCommand, object>(
                    new AssociateCommand(
                        Fields.Key(BrainFields.Required(data, "newer", 128)),
                        Fields.Key(BrainFields.Required(data, "older", 128)),
                        BrainFields.Required(data, "kind", 32),
                        active.GetBoolean())).Require();
            case "brain/contexts":
                Fields.Object(data, "offset", "limit");
                return queries.Get<WorkingContextsQuery, List<Focus>>(new WorkingContextsQuery(
                    Fields.Number(data, "offset", 0),
                    Fields.Number(data, "limit", 64))).Require();
            case "brain/limits":
                Fields.Object(data, "contexts", "detailBytes");
                return commands.Send<LimitAttentionCommand, AttentionLimit>(
                    new LimitAttentionCommand(
                        Fields.Number(data, "contexts", -1),
                        Fields.Number(data, "detailBytes", -1))).Require();
            case "brain/focus":
                Fields.Object(data, "conversationId", "contextId", "objective");
                return commands.Send<FocusConversationCommand, object>(
                    new(
                        Fields.Key(BrainFields.Required(data, "conversationId", 128)),
                        Fields.Key(BrainFields.Required(data, "contextId", 128)),
                        BrainFields.Required(data, "objective", 256))).Require();
            case "brain/context-history":
                Fields.Object(data, "contextId", "after", "archive");
                return queries.Get<ContextHistoryQuery, HistoryPage>(
                    new ContextHistoryQuery(
                        Fields.Key(BrainFields.Required(data, "contextId", 128)),
                        Fields.Number(data, "after", 0),
                        IncludeArchive(data),
                        PendingOnly: false,
                        Current: null)).Require();
            case "brain/replace":
                return ReplaceContext(data);
            case "brain/compact":
                Fields.Object(data, "contextId", "expectedRevision");
                return commands.Send<CompactFocusCommand, List<Focus>>(
                    new CompactFocusCommand(
                        Fields.Key(BrainFields.Required(data, "contextId", 128)),
                        Fields.Number(data, "expectedRevision", -1))).Require();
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
        return commands.Send<ReviewFocusCommand, List<Focus>>(new ReviewFocusCommand(new(
                Fields.Key(BrainFields.Required(data, "contextId", 128)),
                Fields.Number(data, "expectedRevision", -1),
                BrainFields.Required(data, "level", 16),
                Fields.Text(data, "summary", 4096) ?? throw new ApiError(422, "invalid_summary"),
                events.EnumerateArray().Select(e => e.GetString()!).ToArray()))).Require();
    }
}
