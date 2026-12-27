namespace Orux.Core.Storage;

/// <summary>Defines storage operations for followup subjects.</summary>
public abstract class FollowupSubjectsMap
{
    /// <summary>Projects origin data from followup subjects.</summary>
    public sealed class OriginRow
    {
        /// <summary>Gets the focus.</summary>
        public string? Focus { get; init; }
        /// <summary>Gets the objective.</summary>
        public string? Objective { get; init; }
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the source.</summary>
        public string Source { get; init; } = null!;
        /// <summary>Indicates whether archived applies.</summary>
        public bool Archived { get; init; }
    }

    /// <summary>Returns origin for followup subjects.</summary>
    public abstract List<OriginRow> Origin(string key, string thread);
    /// <summary>Inserts followup subjects data for capture subject.</summary>
    public abstract int InsertCaptureSubject(string work, string run);
}
