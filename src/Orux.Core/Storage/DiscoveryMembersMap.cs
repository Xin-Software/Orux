namespace Orux.Core.Storage;

/// <summary>Defines storage operations for discovery members.</summary>
public abstract class DiscoveryMembersMap
{
    /// <summary>Projects discovery view data from discovery members.</summary>
    public sealed class DiscoveryViewRow
    {
        /// <summary>Gets the reply.</summary>
        public string? Reply { get; init; }
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
    }

    /// <summary>Returns discovery view for discovery members.</summary>
    public abstract List<DiscoveryViewRow> DiscoveryView(
        string sourceId,
        string origin);
    /// <summary>Checks for matching event records in discovery members.</summary>
    public abstract long? HasEvent(string origin);
    /// <summary>Reads discovery members data for discovery member.</summary>
    public abstract long? ReadDiscoveryMember(string item, string eventId);
    /// <summary>Inserts discovery members data for queue episode.</summary>
    public abstract int InsertQueueEpisode(string eventArg, string item);
}
