namespace Orux.Core.Storage;

internal abstract class DiscoverySignalsMap
{
    internal sealed class DiscoverySignalsRow
    {
        internal string Item { get; init; } = null!;
        internal string Document { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Relevance { get; init; } = null!;
    }

    internal abstract List<DiscoverySignalsRow> DiscoverySignals();
    internal abstract long? HasItem(string item);
    internal abstract int InsertSignal(
        string item,
        string document,
        long revision,
        string relevance);
    internal abstract int UpdateOfferExperience(string eventId, string? runId);
}
