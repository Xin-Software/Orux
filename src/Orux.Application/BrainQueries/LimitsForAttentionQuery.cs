using static Orux.Application.Ledger.ConversationAttention;

namespace Orux.Application.BrainQueries;

/// <summary>Requests limits for attention data.</summary>
public sealed record LimitsForAttentionQuery()
    : IQuery<AttentionLimit>;

internal sealed class LimitsForAttentionHandler(
    LimitsForAttentionReader reader) : IQueryHandler<LimitsForAttentionQuery, AttentionLimit>
{
    /// <inheritdoc />
    public Result<AttentionLimit> Handle(
        LimitsForAttentionQuery query,
        CancellationToken cancellation) =>
        Result<AttentionLimit>.Success(reader.Read(query));
}

internal sealed class LimitsForAttentionReader(ConversationTables conversationTables,
    LedgerStorage writer)
{
    internal AttentionLimit Read(LimitsForAttentionQuery message)
    {
        lock (writer.Sync)
            return conversationTables.AttentionLimits.LimitsForAttention()
                .Select(r => new AttentionLimit(r.Contexts, r.Bytes)).Single();
    }
}
