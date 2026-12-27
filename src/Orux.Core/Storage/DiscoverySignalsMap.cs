namespace Orux.Core.Storage;

/// <summary>Defines storage operations for discovery signals.</summary>
public abstract class DiscoverySignalsMap
{
    /// <summary>Projects discovery signals data from discovery signals.</summary>
    public sealed class DiscoverySignalsRow
    {
        /// <summary>Gets the item.</summary>
        public string Item { get; init; } = null!;
        /// <summary>Gets the document.</summary>
        public string Document { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the relevance.</summary>
        public string Relevance { get; init; } = null!;
    }

    /// <summary>Returns discovery signals for discovery signals.</summary>
    public abstract List<DiscoverySignalsRow> DiscoverySignals();
    /// <summary>Checks for matching item records in discovery signals.</summary>
    public abstract long? HasItem(string item);
    /// <summary>Inserts discovery signals data for signal.</summary>
    public abstract int InsertSignal(
        string item,
        string document,
        long revision,
        string relevance);
    /// <summary>Updates discovery signals data for offer experience.</summary>
    public abstract int UpdateOfferExperience(string eventId, string? runId);
}
