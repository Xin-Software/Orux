namespace Orux.Core.Storage;

/// <summary>Defines storage operations for discovery cues.</summary>
public abstract class DiscoveryCuesMap
{
    /// <summary>Projects prior opportunities data from discovery cues.</summary>
    public sealed class PriorOpportunitiesRow
    {
        /// <summary>Gets the reply.</summary>
        public string? Reply { get; init; }
        /// <summary>Gets the focus.</summary>
        public string? Focus { get; init; }
        /// <summary>Gets the origin.</summary>
        public string Origin { get; init; } = null!;
        /// <summary>Gets the reason.</summary>
        public string Reason { get; init; } = null!;
    }

    /// <summary>Returns prior opportunities for discovery cues.</summary>
    public abstract List<PriorOpportunitiesRow> PriorOpportunities(string id);
    /// <summary>Inserts discovery cues data for attach opportunities.</summary>
    public abstract int InsertAttachOpportunities(string item, string run);
}
