using static Orux.Application.Ledger.ConversationAttention;
using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the limit attention operation.</summary>
public sealed record LimitAttentionCommand(long Contexts, long Bytes)
    : ICommand<AttentionLimit>;

internal sealed class LimitAttentionHandler(
    LimitsForAttentionReader limitsForAttentionReader,
    ConversationTables conversationTables,
    ConversationAttention ledger)
    : ICommandHandler<LimitAttentionCommand, AttentionLimit>
{
    /// <inheritdoc />
    public Result<AttentionLimit> Handle(
        LimitAttentionCommand message,
        CancellationToken cancellation)
    {
        if (message.Contexts is < 0 or > int.MaxValue || message.Bytes is < 4096 or > 16777216)
            throw new ApiError(422, "invalid_attention_limit");
        conversationTables.AttentionLimits.UpdateLimitAttention(message.Contexts, message.Bytes);
        ledger.FitAttention(null);
        ledger.Journal.CapacityChanged();
        return Result<AttentionLimit>.Success(
            limitsForAttentionReader.Read(new LimitsForAttentionQuery()));
    }
}
