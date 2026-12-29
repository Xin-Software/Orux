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

    // Capture the accepted action. A deferred activation can select another subject later.
    internal void CaptureSubject(string work, string run) =>
        writer.Conversation.CaptureSubject(work, run);

    internal static string? WorkKey(string eventId, string message)
    {
        if (IsReview(eventId))
            return ReviewPrefix + ReviewId(eventId);
        if (!eventId.StartsWith(WorkflowPrefix, StringComparison.Ordinal))
            return null;
        using JsonDocument data = JsonDocument.Parse(message);
        return WorkflowPrefix + data.RootElement.GetProperty("runId").GetString();
    }

    internal Subject? Origin(string? key, string thread)
    {
        if (key == null)
            return null;
        return writer.Conversation.Origin(key, thread).Select(row => new Subject(
            row.Event,
            row.Source,
            row.Focus,
            row.Objective,
            row.Archived)).SingleOrDefault();
    }

    private void PinFollowup(string eventId, string thread, string key)
    {
        Subject? origin = Origin(key, thread);
        writer.Conversation.PinFollowup(
            eventId,
            origin is { Archived: false } ? origin.ContextId : null,
            origin?.Objective);
    }

    internal bool HasSubject(string eventId) =>
        writer.Conversation.GetFocusByEvent(eventId) is string;

    bool IConversationAttentionProjection.HasSubject(string eventId) =>
        HasSubject(eventId);
}
