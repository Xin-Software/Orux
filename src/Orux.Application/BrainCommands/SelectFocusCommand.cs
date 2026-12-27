using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the select focus operation.</summary>
public sealed record SelectFocusCommand(
    BrainReceipt Item,
    string Id,
    string? Objective)
    : ICommand<bool>;

internal sealed class SelectFocusHandler(ConversationAttention ledger)
    : ICommandHandler<SelectFocusCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(SelectFocusCommand message, CancellationToken cancellation)
    {
        return Result<bool>.Success(
            ledger.PinSelection(message.Item, message.Id, message.Objective));
    }
}
