using Orux.Core;

namespace Orux.Application.ConversationQueries;

/// <summary>Requests dialogue attention data.</summary>
public sealed record DialogueAttentionQuery(
    BrainReceipt Item,
    BrainSettings Settings) : IQuery<object?>;

internal sealed class DialogueAttentionHandler(
    ConversationAttention ledger) : IQueryHandler<DialogueAttentionQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(DialogueAttentionQuery request, CancellationToken cancellation) =>
        Result<object?>.Success(ledger.DialogueAttention(request.Item, request.Settings));
}
