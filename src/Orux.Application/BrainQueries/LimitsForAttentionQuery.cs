using static Orux.Application.Ledger.ConversationAttention;

namespace Orux.Application.BrainQueries;

/// <summary>Requests limits for attention data.</summary>
public sealed record LimitsForAttentionQuery()
    : IQuery<AttentionLimit>;

internal sealed class LimitsForAttentionHandler(
    LimitsForAttentionReader reader) : ISyncQueryHandler<LimitsForAttentionQuery, AttentionLimit>
{
    /// <inheritdoc />
    public Result<AttentionLimit> Handle(
        LimitsForAttentionQuery query,
        CancellationToken cancellation) =>
        Result<AttentionLimit>.Success(reader.Read(query));
}

internal sealed class LimitsForAttentionReader(IConversationReader conversationReader,
    ILedgerReader ledgerReader)
{
    internal AttentionLimit Read(LimitsForAttentionQuery message)
    {
        lock (ledgerReader.Sync)
            return conversationReader.LimitsForAttention()
                .Select(r => new AttentionLimit(r.Contexts, r.Bytes)).Single();
    }
}
