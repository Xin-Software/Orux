using Orux.Core;

namespace Orux.Application.ExecutionCommands;

/// <summary>Stages a checkpoint for the current operator event.</summary>
public sealed record DraftCheckpointCommand(
    BrainReceipt Item,
    string Body,
    long Expected)
    : ICommand<object>;

internal sealed class DraftCheckpointHandler(
    Catalog catalog,
    IConversationStore conversationStore,
    ConversationReader conversationReader)
    : ISyncCommandHandler<DraftCheckpointCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(DraftCheckpointCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        if (!BrainInbox.IsOperatorEvent(item.EventId))
            throw new ApiError(403, "operator_required");
        if (message.Body.Length > 2048)
            throw new ApiError(422, "checkpoint_too_long");
        catalog.Secrets.Reject(message.Body);
        if (message.Expected != (conversationReader.CurrentCheckpoint(item)?.Revision ?? 0))
            return Result<object>.Success((object)new { staged = false, conflict = true });
        int changed = conversationStore.DraftCheckpoint(
                        item.RunId,
                        message.Body.Trim(),
                        item.EventId,
                        message.Expected);
        return Result<object>.Success(new { staged = changed == 1 });
    }
}
