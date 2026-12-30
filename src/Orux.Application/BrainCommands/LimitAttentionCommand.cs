using static Orux.Application.Conversations.FocusHistory;
using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the limit attention operation.</summary>
public sealed record LimitAttentionCommand(long Contexts, long Bytes)
    : ICommand<AttentionLimit>;

internal sealed class LimitAttentionHandler(
    DecisionJournal journal,
    ConversationAttentionReader reader,
    IConversationStore conversationStore,
    AttentionCapacity ledger)
    : ISyncCommandHandler<LimitAttentionCommand, AttentionLimit>
{
    /// <inheritdoc />
    public Result<AttentionLimit> Handle(
        LimitAttentionCommand message,
        CancellationToken cancellation)
    {
        if (message.Contexts is < 0 or > int.MaxValue || message.Bytes is < 4096 or > 16777216)
            throw new ApiError(422, "invalid_attention_limit");
        conversationStore.SetAttentionLimits(message.Contexts, message.Bytes);
        ledger.FitAttention(null);
        journal.CapacityChanged();
        return Result<AttentionLimit>.Success(
            reader.Limits());
    }
}
