namespace Orux.Application.Brain.Queries;

internal sealed record AttentionQuery(BrainReceipt Item, int Limit)
    : IQuery<AttentionView?>;

internal sealed class AttentionHandler(
    AttentionReader reader) : ISyncQueryHandler<AttentionQuery, AttentionView?>
{
    /// <inheritdoc />
    public Result<AttentionView?> Handle(AttentionQuery query, CancellationToken cancellation) =>
        Result<AttentionView?>.Success(reader.Read(query));
}

internal sealed class AttentionReader(
    ConversationAttentionReader ledger)
{
    internal AttentionView? Read(AttentionQuery message)
    {
        return ledger.HasSubject(
            message.Item.EventId) ? ledger.ReadAttention(message.Item, message.Limit) : null;
    }
}
