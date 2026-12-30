namespace Orux.Application.Conversations.Queries;

/// <summary>Requests dialogue attention data.</summary>
public sealed record DialogueAttentionQuery(
    BrainReceipt Item,
    BrainSettings Settings) : IQuery<DialogueCue?>;

internal sealed class DialogueAttentionHandler(
    ConversationAttentionReader ledger) : ISyncQueryHandler<DialogueAttentionQuery, DialogueCue?>
{
    /// <inheritdoc />
    public Result<DialogueCue?> Handle(
        DialogueAttentionQuery request,
        CancellationToken cancellation) =>
        Result<DialogueCue?>.Success(ledger.DialogueAttention(request.Item, request.Settings));
}
