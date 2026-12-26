using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteConversation
{
    internal object DraftCheckpoint(BrainReceipt item, string body, long expected)
    {
        if (!BrainOperations.IsOperatorEvent(item.EventId))
            throw new ApiError(403, "operator_required");
        if (body.Length > 2048)
            throw new ApiError(422, "checkpoint_too_long");
        catalog.Secrets.Reject(body);
        return writer.Write(
            () =>
            {
                if (expected != (CurrentCheckpoint(item)?.Revision ?? 0))
                    return (object)new { staged = false, conflict = true };
                int changed = writer.Conversation.WorkDrafts.InsertDraftCheckpoint(
                                item.RunId,
                                body.Trim(),
                                item.EventId,
                                expected);
                return new { staged = changed == 1 };
            });
    }

    internal void CommitCheckpoint(BrainReceipt item)
    {
        if (writer.Conversation.WorkDrafts.GetExpectedByRun(item.RunId)
            is long expected && expected ==
            (CurrentCheckpoint(item)?.Revision
                ?? 0))
            SaveCheckpoint(item);
        writer.Conversation.WorkDrafts.DeleteCommitCheckpoint(item.RunId);
    }

    private void SaveCheckpoint(BrainReceipt item)
    {
        writer.Conversation.WorkCheckpoints.InsertSaveCheckpoint(item.EventId);
    }

    internal object? WorkingCheckpoint(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            if (CurrentCheckpoint(item) is not { } note)
                return null;
            if (note.Body.Length == 0)
                return new { revision = note.Revision };
            return new { eventId = note.EventId, text = note.Body, revision = note.Revision };
        }
    }

    private sealed record CheckpointNote(string EventId, string Body, long Revision);

    private CheckpointNote? CurrentCheckpoint(BrainReceipt item)
    {
        string? route = Route(item.EventId);
        return writer.Conversation.WorkCheckpoints.CurrentCheckpoint(item.ConversationId, route)
            .Select(r => new CheckpointNote(r.Event, r.Body, r.Position)).SingleOrDefault();
    }
}
