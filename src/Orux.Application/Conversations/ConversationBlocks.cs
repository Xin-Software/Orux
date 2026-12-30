namespace Orux.Application.Conversations;

internal sealed class ConversationBlocks(
    IConversationReader conversationData)
{
    // Positions are immutable within a conversation and route. Never duplicate source text.

    internal const int BlockSize = 4;

    internal bool ClosedBlock(string origin) =>
        conversationData.IsBlockClosed(
                                origin,
                                BlockSize);

    internal sealed record Extract(string EventId, string Message, string Reply);
}
