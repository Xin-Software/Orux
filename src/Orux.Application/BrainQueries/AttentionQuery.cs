using Orux.Core;

namespace Orux.Application.BrainQueries;

internal sealed record AttentionQuery(BrainReceipt Item, int Limit)
    : IQuery<object?>;

internal sealed class AttentionHandler(
    AttentionReader reader) : IQueryHandler<AttentionQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(AttentionQuery query, CancellationToken cancellation) =>
        Result<object?>.Success(reader.Read(query));
}

internal sealed class AttentionReader(
    LedgerStorage writer,
    ConversationAttention ledger)
{
    internal object? Read(AttentionQuery message)
    {
        lock (writer.Sync)
            return ledger.HasSubject(
                message.Item.EventId) ? ledger.ReadAttention(message.Item, message.Limit) : null;
    }
}
