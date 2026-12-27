namespace Orux.Core.Storage;

/// <summary>Defines storage operations for opportunity cues.</summary>
public abstract class OpportunityCuesMap
{
    /// <summary>Projects opportunities data from opportunity cues.</summary>
    public sealed class OpportunitiesRow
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

    /// <summary>Returns opportunities for opportunity cues.</summary>
    public abstract List<OpportunitiesRow> Opportunities();
    /// <summary>Inserts opportunity cues data for record opportunity.</summary>
    public abstract int InsertRecordOpportunity(string origin);
    /// <summary>Inserts opportunity cues data for record opportunity origin.</summary>
    public abstract int InsertRecordOpportunityOrigin(string origin);
    /// <summary>Inserts opportunity cues data for record review cue.</summary>
    public abstract int InsertRecordReviewCue(string origin, string reason);
    /// <summary>Updates opportunity cues data for opportunities.</summary>
    public abstract int UpdateOpportunities(string? runId, string origin);
    /// <summary>Updates opportunity cues data for record opportunity.</summary>
    public abstract int UpdateRecordOpportunity(string eventId);
}
