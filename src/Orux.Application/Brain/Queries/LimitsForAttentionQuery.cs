using static Orux.Application.Conversations.FocusHistory;

namespace Orux.Application.Brain.Queries;

/// <summary>Requests limits for attention data.</summary>
public sealed record LimitsForAttentionQuery()
    : IQuery<AttentionLimit>;

internal sealed class LimitsForAttentionHandler(
    ConversationAttentionReader reader) : ISyncQueryHandler<LimitsForAttentionQuery, AttentionLimit>
{
    /// <inheritdoc />
    public Result<AttentionLimit> Handle(
        LimitsForAttentionQuery query,
        CancellationToken cancellation) =>
        Result<AttentionLimit>.Success(reader.Limits());
}
