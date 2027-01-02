using static Orux.Application.Conversations.WorkCheckpoints;

namespace Orux.Application.Conversations;

internal sealed class ConversationReader(
    IConversationReader conversationData,
    IDiscoveryReader discoveryData)
{
    // Only an explicit route partitions dialogue. The current subject can change mid-turn.
    internal string? Route(string eventId) =>
        conversationData.ReadRoute(eventId);

    private const int BlockSize = 4;
    internal sealed record Extract(string EventId, string Message, string Reply);

    internal List<Extract>? DiscoveryBlock(BrainReceipt item)
    {
        var scope =
            discoveryData.DiscoveryBlock(item.RunId, BlockSize).Select(r => new
            {
                Thread = r.Thread,
                Route = r.Route,
                End = r.Position,
            }).SingleOrDefault();
        if (scope == null)
            return null;
        long start = scope.End - BlockSize + 1;
        return conversationData.ExtractBlock(
            scope.Thread,
            scope.Route,
            start,
            scope.End).Select(r => new Extract(
                r.Event,
                FocusHistory.Excerpt(r.Message, 96),
                FocusHistory.Excerpt(r.Reply, 64))).ToList();
    }

    internal CheckpointNote? CurrentCheckpoint(BrainReceipt item)
    {
        string? route = Route(item.EventId);
        return conversationData.CurrentCheckpoint(item.ConversationId, route)
            .Select(r => new CheckpointNote(r.Event, r.Body, r.Position)).SingleOrDefault();
    }
}
