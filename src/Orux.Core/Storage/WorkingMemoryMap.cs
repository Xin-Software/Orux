namespace Orux.Core.Storage;

/// <summary>Defines storage operations for working memory.</summary>
public abstract class WorkingMemoryMap
{
    /// <summary>Projects context history data from working memory.</summary>
    public sealed class ContextHistoryRow
    {
        /// <summary>Gets the objective.</summary>
        public string Objective { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the level.</summary>
        public string Level { get; init; } = null!;
        /// <summary>Gets the cue.</summary>
        public string Cue { get; init; } = null!;
    }

    /// <summary>Projects find subjects data from working memory.</summary>
    public sealed class FindSubjectsRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the objective.</summary>
        public string Objective { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the cue.</summary>
        public string Cue { get; init; } = null!;
    }

    /// <summary>Projects older subjects data from working memory.</summary>
    public sealed class OlderSubjectsRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the level.</summary>
        public string Level { get; init; } = null!;
        /// <summary>Gets the visits.</summary>
        public long Visits { get; init; }
        /// <summary>Gets the last use.</summary>
        public string LastUse { get; init; } = null!;
        /// <summary>Gets the pending.</summary>
        public long Pending { get; init; }
        /// <summary>Indicates whether has obligations applies.</summary>
        public bool HasObligations { get; init; }
    }

    /// <summary>Returns context history for working memory.</summary>
    public abstract List<ContextHistoryRow> ContextHistory(string id, bool archive);
    /// <summary>Finds subjects.</summary>
    public abstract List<FindSubjectsRow> FindSubjects(string query, long offset);
    /// <summary>Gets level by identifier.</summary>
    public abstract object? GetLevelById(string id);
    /// <summary>Gets revision by identifier.</summary>
    public abstract object? GetRevisionById(string id);
    /// <summary>Returns older subjects for working memory.</summary>
    public abstract List<OlderSubjectsRow> OlderSubjects(
        string? previous,
        int recentSubjects);
    /// <summary>Reads working memory data for attention.</summary>
    public abstract object? ReadAttention(string id);
    /// <summary>Reads working memory data for emergency cue.</summary>
    public abstract object? ReadEmergencyCue(string id);
    /// <summary>Reads working memory data for over capacity.</summary>
    public abstract long? ReadOverCapacity(long contexts, long detailBytes);
    /// <summary>Reads working memory data for subject count.</summary>
    public abstract object? ReadSubjectCount();
    /// <summary>Reads working memory data for verify replacement.</summary>
    public abstract long? ReadVerifyReplacement(string id, long expected);
    /// <summary>Inserts working memory data for ensure subject.</summary>
    public abstract int InsertEnsureSubject(string id, string objective, string lastUse);
    /// <summary>Updates working memory data for store representation.</summary>
    public abstract int UpdateStoreRepresentation(string id, string level, string summary);
}
