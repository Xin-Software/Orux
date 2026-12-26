namespace Orux.Core.Storage;

internal abstract class DiscoveryMembersMap
{
    internal sealed class DiscoveryViewRow
    {
        internal string? Reply { get; init; }
        internal string Event { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Message { get; init; } = null!;
    }

    internal abstract List<DiscoveryViewRow> DiscoveryView(
        string sourceId,
        string origin);
    internal abstract long? HasEvent(string origin);
    internal abstract long? ReadDiscoveryMember(string item, string eventId);
    internal abstract int InsertQueueEpisode(string eventArg, string item);
}
