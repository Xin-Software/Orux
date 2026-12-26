using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteConversation
{
    internal object DraftCheckpoint(BrainReceipt item, string body, long expected)
    {
        if (!BrainInbox.IsOperatorEvent(item.EventId))
            throw new ApiError(403, "operator_required");
        if (body.Length > 2048)
            throw new ApiError(422, "checkpoint_too_long");
        catalog.Secrets.Reject(body);
        return writer.Commands.Send<DraftCheckpointCommand, object>(
            new DraftCheckpointCommand(item, body, expected)).Value;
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

    internal sealed record CheckpointNote(string EventId, string Body, long Revision);

    internal CheckpointNote? CurrentCheckpoint(BrainReceipt item)
    {
        string? route = Route(item.EventId);
        return writer.Conversation.WorkCheckpoints.CurrentCheckpoint(item.ConversationId, route)
            .Select(r => new CheckpointNote(r.Event, r.Body, r.Position)).SingleOrDefault();
    }
}

internal sealed record DraftCheckpointCommand(
    BrainReceipt Item,
    string Body,
    long Expected)
    : ICommand<object>;

internal sealed class DraftCheckpointHandler(
    SqliteWriteContext writer,
    SqliteConversation ledger)
    : CommandHandler<DraftCheckpointCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(DraftCheckpointCommand message)
    {
        BrainReceipt item = message.Item;
        if (message.Expected != (ledger.CurrentCheckpoint(item)?.Revision ?? 0))
            return (object)new { staged = false, conflict = true };
        int changed = writer.Conversation.WorkDrafts.InsertDraftCheckpoint(
                        item.RunId,
                        message.Body.Trim(),
                        item.EventId,
                        message.Expected);
        return new { staged = changed == 1 };
    }
}

internal sealed record WorkingCheckpointQuery(BrainReceipt Item)
    : IQuery<object?>;

internal sealed class WorkingCheckpointHandler(
    SqliteWriteContext writer,
    SqliteConversation ledger)
    : QueryHandler<WorkingCheckpointQuery, object?>
{
    /// <inheritdoc />
    protected override object? Execute(WorkingCheckpointQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            if (ledger.CurrentCheckpoint(item) is not { } note)
                return null;
            if (note.Body.Length == 0)
                return new { revision = note.Revision };
            return new { eventId = note.EventId, text = note.Body, revision = note.Revision };
        }
    }
}
