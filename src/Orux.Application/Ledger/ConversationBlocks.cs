
namespace Orux.Application.Ledger;

/// <summary>Provides ledger conversation operations.</summary>
internal sealed partial class LedgerConversation
{
    private readonly IConversationStore conversationData;
    private readonly ConversationReader conversationReader;

    internal LedgerConversation(
        IConversationStore conversationData,
        ConversationReader conversationReader)
    {
        this.conversationData = conversationData;
        this.conversationReader = conversationReader;
    }

    // Positions are immutable within a conversation and route. Never duplicate source text.

    internal const int BlockSize = 4;

    internal bool ClosedBlock(string origin) =>
        conversationData.IsBlockClosed(
                                origin,
                                BlockSize);

    internal sealed record Extract(string EventId, string Message, string Reply);
}
