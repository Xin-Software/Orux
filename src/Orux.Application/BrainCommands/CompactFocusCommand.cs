using static Orux.Application.Conversations.FocusHistory;
using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the compact focus operation.</summary>
public sealed record CompactFocusCommand(string Id, long Expected)
    : ICommand<List<Focus>>;

internal sealed class CompactFocusHandler(ConversationAttentionReader attentionReader,
    FocusReplacement replacement,
    AttentionCapacity capacity)
    : ISyncCommandHandler<CompactFocusCommand, List<Focus>>
{
    /// <inheritdoc />
    public Result<List<Focus>> Handle(CompactFocusCommand message, CancellationToken cancellation)
    {
        replacement.VerifyReplacement(message.Id, message.Expected);
        if (!capacity.ReduceFocus(message.Id, true))
            throw new ApiError(409, "context_retired");
        capacity.VerifyDetailLimit();
        return Result<List<Focus>>.Success(attentionReader.WorkingContexts());
    }
}
