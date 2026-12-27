namespace Orux.Application.BrainQueries;

internal sealed record AttentionQuery(BrainReceipt Item, int Limit)
    : IQuery<object?>;

internal sealed class AttentionHandler(
    AttentionReader reader) : ISyncQueryHandler<AttentionQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(AttentionQuery query, CancellationToken cancellation) =>
        Result<object?>.Success(reader.Read(query));
}

internal sealed class AttentionReader(
    ILedgerReader ledgerReader,
    ConversationAttention ledger)
{
    internal object? Read(AttentionQuery message)
    {
        lock (ledgerReader.Sync)
            return ledger.HasSubject(
                message.Item.EventId) ? ledger.ReadAttention(message.Item, message.Limit) : null;
    }
}
