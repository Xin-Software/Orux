using static Orux.Application.Ledger.ConversationAttention;
using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the compact focus operation.</summary>
public sealed record CompactFocusCommand(string Id, long Expected)
    : ICommand<List<Focus>>;

internal sealed class CompactFocusHandler(ConversationAttentionReader attentionReader,
    ConversationAttention ledger)
    : ISyncCommandHandler<CompactFocusCommand, List<Focus>>
{
    /// <inheritdoc />
    public Result<List<Focus>> Handle(CompactFocusCommand message, CancellationToken cancellation)
    {
        ledger.VerifyReplacement(message.Id, message.Expected);
        if (!ledger.ReduceFocus(message.Id, true))
            throw new ApiError(409, "context_retired");
        ledger.VerifyDetailLimit();
        return Result<List<Focus>>.Success(attentionReader.WorkingContexts());
    }
}
