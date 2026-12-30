using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Provides ledger conversation operations.</summary>
public sealed partial class LedgerConversation : IConversationProjection
{
    private readonly ICommandBus commands;
    private readonly IConversationStore conversationData;
    private readonly IDiscoveryReader discoveryData;
    private readonly Catalog catalog;

    internal LedgerConversation(
        ICommandBus commands,
        IConversationStore conversationData,
        IDiscoveryReader discoveryData,
        Catalog catalog)
    {
        this.commands = commands;
        this.conversationData = conversationData;
        this.discoveryData = discoveryData;
        this.catalog = catalog;
    }

    // Only an explicit route partitions dialogue. The current subject can change mid-turn.
    internal string? Route(string eventId) =>
        conversationData.ReadRoute(eventId);
    // Positions are immutable within a conversation and route. Never duplicate source text.

    internal const int BlockSize = 4;

    internal bool ClosedBlock(string origin) =>
        conversationData.IsBlockClosed(
                                origin,
                                BlockSize);

    internal sealed record Extract(string EventId, string Message, string Reply);

    // Leaf summaries excerpt each exchange. Older pairs retain the edges of both children.
    internal List<Extract> ExtractBlock(string thread, string? route, long end, long size)
    {
        long start = end - size + 1;
        long middle = start + size / 2;
        return conversationData.ExtractBlock(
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
            discoveryData.DiscoveryBlock(item.RunId, BlockSize).Select(r => new
            {
                Thread = r.Thread,
                Route = r.Route,
                End = r.Position,
            }).SingleOrDefault();
        return scope == null ? null
            : ExtractBlock(scope.Thread, scope.Route, scope.End, BlockSize);
    }

    string? IConversationProjection.Route(string eventId) =>
        Route(eventId);

    List<Extract> IConversationProjection.ExtractBlock(
        string thread,
        string? route,
        long end,
        long size) =>
        ExtractBlock(thread, route, end, size);

    object? IConversationProjection.DiscoveryBlock(BrainReceipt item) =>
        DiscoveryBlock(item);
}
