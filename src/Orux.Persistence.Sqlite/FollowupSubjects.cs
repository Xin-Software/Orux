using System.Text.Json;
using static Orux.Persistence.Sqlite.BrainOperations;

namespace Orux.Persistence.Sqlite;

internal sealed partial class AttentionCommands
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
        writer.Conversation.FollowupSubjects.InsertCaptureSubject(work, run);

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
        return writer.Conversation.FollowupSubjects.Origin(key, thread).Select(row => new Subject(
            row.Event,
            row.Source,
            row.Focus,
            row.Objective,
            row.Archived)).SingleOrDefault();
    }

    private void PinFollowup(string eventId, string thread, string key)
    {
        Subject? origin = Origin(key, thread);
        writer.Conversation.FocusPins.InsertPinFollowup(
            eventId,
            origin is { Archived: false } ? origin.ContextId : null,
            origin?.Objective);
    }

    private bool HasSubject(string eventId) =>
        writer.Conversation.FocusPins.GetFocusByEvent(eventId) is string;
}
