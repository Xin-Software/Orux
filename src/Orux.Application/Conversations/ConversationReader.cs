using static Orux.Application.Conversations.WorkCheckpoints;
using static Orux.Application.Conversations.ConversationBlocks;

namespace Orux.Application.Conversations;

internal sealed class ConversationReader(
    IConversationReader conversationData,
    IDiscoveryReader discoveryData)
{
    // Only an explicit route partitions dialogue. The current subject can change mid-turn.
    internal string? Route(string eventId) =>
        conversationData.ReadRoute(eventId);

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
                       FocusHistory.Excerpt(r.Message, 96),
                       FocusHistory.Excerpt(r.Reply, 64))).ToList();
    }

    internal List<Extract>? DiscoveryBlock(BrainReceipt item)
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

    internal CheckpointNote? CurrentCheckpoint(BrainReceipt item)
    {
        string? route = Route(item.EventId);
        return conversationData.CurrentCheckpoint(item.ConversationId, route)
            .Select(r => new CheckpointNote(r.Event, r.Body, r.Position)).SingleOrDefault();
    }
}
