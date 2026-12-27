using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the attend operation.</summary>
public sealed record AttendCommand(
    BrainReceipt Item,
    int Limit,
    bool Retain,
    string? ContextId,
    string? Objective)
    : ICommand<object?>;

internal sealed class AttendHandler(
    ConversationAttention Attention,
    HasExplicitRouteReader hasExplicitRouteReader,
    AttentionReader attentionReader,
    ConversationTables conversationTables)
    : ICommandHandler<AttendCommand, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(AttendCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        if (IsOperatorEvent(
            item.EventId) && !hasExplicitRouteReader.Read(new HasExplicitRouteQuery(item.EventId)))
            Attention.PinSelection(
                item,
                message.ContextId ?? throw new ApiError(422, "context_required"),
                message.Objective);
        if (conversationTables.FocusPins.UpdateAttend(
                message.Retain ? item.RunId : null,
                item.EventId) == 0)
            throw new ApiError(409, "context_changed");
        if (!message.Retain && IsOperatorEvent(item.EventId))
            conversationTables.DialogueExclusions.InsertAttend(item.EventId);
        return Result<object?>.Success(
            attentionReader.Read(new AttentionQuery(item, message.Limit)));
    }
}
