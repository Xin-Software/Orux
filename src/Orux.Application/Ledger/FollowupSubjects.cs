using System.Text.Json;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.Ledger;

public sealed partial class ConversationAttention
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
}
