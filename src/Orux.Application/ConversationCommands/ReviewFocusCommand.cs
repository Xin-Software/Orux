using static Orux.Application.Ledger.ConversationAttention;

namespace Orux.Application.ConversationCommands;

/// <summary>Requests the review focus operation.</summary>
public sealed record ReviewFocusCommand(Replacement Replacement)
    : ICommand<List<Focus>>;

internal sealed class ReviewFocusHandler(ConversationAttentionReader attentionReader,
    ConversationAttention ledger)
    : ISyncCommandHandler<ReviewFocusCommand, List<Focus>>
{
    /// <inheritdoc />
    public Result<List<Focus>> Handle(ReviewFocusCommand message, CancellationToken cancellation)
    {
        Replacement replacement = message.Replacement;
        ledger.ReplaceFocus(replacement);
        return Result<List<Focus>>.Success(attentionReader.WorkingContexts());
    }
}
