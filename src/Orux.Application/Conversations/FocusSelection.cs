using static Orux.Application.Conversations.FocusHistory;
using Orux.Core;
using System.Text.Json;
using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Conversations;

internal sealed class FocusSelection(
    IConversationStore conversationData,
    ConversationAttentionReader attentionReader,
    Catalog Catalog)
{
    internal const string WorkflowPrefix = " workflow ";

    internal sealed record Subject(
        string EventId,
        string RunId,
        string? ContextId,
        string? Objective,
        bool Archived);

    internal static string? WorkKey(string eventId, string message)
    {
        if (IsReview(eventId))
            return ReviewPrefix + ReviewId(eventId);
        if (!eventId.StartsWith(WorkflowPrefix, StringComparison.Ordinal))
            return null;
        using JsonDocument data = JsonDocument.Parse(message);
        return WorkflowPrefix + data.RootElement.GetProperty("runId").GetString();
    }

    private void PinFollowup(string eventId, string thread, string key)
    {
        Subject? origin = attentionReader.Origin(key, thread);
        conversationData.PinFollowup(
            eventId,
            origin is { Archived: false } ? origin.ContextId : null,
            origin?.Objective);
    }

    internal void PinFocus(string eventId, string thread, string message)
    {
        if (WorkKey(eventId, message) is string key)
        {
            PinFollowup(eventId, thread, key);
            return;
        }
        conversationData.PinFocus(eventId, thread, Excerpt(message, 128));
    }

    internal bool PinSelection(BrainReceipt item, string id, string? objective)
    {
        Fields.Key(id);
        Catalog.Secrets.Reject(id);
        if (objective != null)
        {
            if (!ConversationFocus.Valid(objective))
                throw new ApiError(422, "invalid_objective");
            Catalog.Secrets.Reject(objective);
        }
        var focus = new ConversationFocus(
            item.EventId,
            id,
            objective ?? Excerpt(item.Text, 128),
            item.RunId);
        if (!conversationData.Save(focus))
            throw new ApiError(409, "context_changed");
        return true;
    }
}
