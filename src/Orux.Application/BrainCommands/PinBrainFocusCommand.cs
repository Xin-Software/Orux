using Orux.Core;

namespace Orux.Application.BrainCommands;

internal sealed record PinBrainFocusCommand(BrainReceipt Next)
    : ICommand<bool>;

internal sealed class PinBrainFocusHandler(ConversationAttention attention)
    : ICommandHandler<PinBrainFocusCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(PinBrainFocusCommand message, CancellationToken cancellation)
    {
        BrainReceipt next = message.Next;
        attention.PinFocus(next.EventId, next.ConversationId, next.Text);
        return Result<bool>.Success(true);
    }
}
