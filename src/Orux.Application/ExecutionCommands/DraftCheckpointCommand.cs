using Orux.Core;

namespace Orux.Application.ExecutionCommands;

internal sealed record DraftCheckpointCommand(
    BrainReceipt Item,
    string Body,
    long Expected)
    : ICommand<object>;

internal sealed class DraftCheckpointHandler(
    ConversationTables conversationTables,
    LedgerConversation ledger)
    : ICommandHandler<DraftCheckpointCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(DraftCheckpointCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        if (message.Expected != (ledger.CurrentCheckpoint(item)?.Revision ?? 0))
            return Result<object>.Success((object)new { staged = false, conflict = true });
        int changed = conversationTables.WorkDrafts.InsertDraftCheckpoint(
                        item.RunId,
                        message.Body.Trim(),
                        item.EventId,
                        message.Expected);
        return Result<object>.Success(new { staged = changed == 1 });
    }
}
