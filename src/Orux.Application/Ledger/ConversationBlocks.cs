using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Provides ledger conversation operations.</summary>
public sealed partial class LedgerConversation
{
    private readonly LedgerSession writer;
    private readonly Catalog catalog;

    internal LedgerConversation(
        LedgerSession writer,
        Catalog catalog)
    {
        this.writer = writer;
        this.catalog = catalog;
    }

    // Only an explicit route partitions dialogue. The current subject can change mid-turn.
    internal string? Route(string eventId) =>
        writer.Conversation.FocusPins.ReadRoute(eventId) as string;
    // Positions are immutable within a conversation and route. Never duplicate source text.

    internal const int BlockSize = 4;

    internal bool ClosedBlock(string origin) =>
        writer.Conversation.DialogueTurns.ReadClosedBlock(
                                origin,
                                BlockSize) != null;

    internal sealed record Extract(string EventId, string Message, string Reply);

    // Leaf summaries excerpt each exchange. Older pairs retain the edges of both children.
    internal List<Extract> ExtractBlock(string thread, string? route, long end, long size)
    {
        long start = end - size + 1;
        long middle = start + size / 2;
        return writer.Conversation.DialogueTurns.ExtractBlock(
                   thread,
                   route,
                   start,
                   middle - 1,
                   middle,
                   end).Select(r => new Extract(
                       r.Event,
                       ConversationAttention.Excerpt(r.Message, 96),
                       ConversationAttention.Excerpt(r.Reply, 64))).ToList();
    }

    internal object? DiscoveryBlock(BrainReceipt item)
    {
        var scope =
            writer.Discovery.DiscoveryItems.DiscoveryBlock(item.RunId, BlockSize).Select(r => new
            {
                Thread = r.Thread,
                Route = r.Route,
                End = r.Position,
            }).SingleOrDefault();
        return scope == null ? null
            : ExtractBlock(scope.Thread, scope.Route, scope.End, BlockSize);
    }
}
