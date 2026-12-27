namespace Orux.Core.Storage;

/// <summary>Defines storage operations for focus episodes.</summary>
public abstract class FocusEpisodesMap
{
    /// <summary>Projects source edges data from focus episodes.</summary>
    public sealed class SourceEdgesRow
    {
        /// <summary>Gets the kind.</summary>
        public string Kind { get; init; } = null!;
        /// <summary>Gets the target.</summary>
        public string Target { get; init; } = null!;
    }

    /// <summary>Projects context history data from focus episodes.</summary>
    public sealed class ContextHistoryRow
    {
        /// <summary>Gets the sequence number.</summary>
        public long Seq { get; init; }
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
        /// <summary>Gets the reply.</summary>
        public string Reply { get; init; } = null!;
        /// <summary>Indicates whether processed applies.</summary>
        public bool Processed { get; init; }
        /// <summary>Indicates whether archived applies.</summary>
        public bool Archived { get; init; }
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
    }

    /// <summary>Projects experiences data from focus episodes.</summary>
    public sealed class ExperiencesRow
    {
        /// <summary>Gets the prediction.</summary>
        public string? Prediction { get; init; }
        /// <summary>Gets the evaluation.</summary>
        public string? Evaluation { get; init; }
        /// <summary>Gets the observation.</summary>
        public string? Observation { get; init; }
        /// <summary>Gets the desired outcome.</summary>
        public string? DesiredOutcome { get; init; }
        /// <summary>Gets the confidence.</summary>
        public long? Confidence { get; init; }
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the focus.</summary>
        public string Focus { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
        /// <summary>Gets the excerpt.</summary>
        public string Excerpt { get; init; } = null!;
    }

    /// <summary>Projects related episodes data from focus episodes.</summary>
    public sealed class RelatedEpisodesRow
    {
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the focus.</summary>
        public string Focus { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
        /// <summary>Gets the reply.</summary>
        public string Reply { get; init; } = null!;
        /// <summary>Indicates whether truncated applies.</summary>
        public bool Truncated { get; init; }
    }

    /// <summary>Projects attention data from focus episodes.</summary>
    public sealed class AttentionRow
    {
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
        /// <summary>Gets the reply.</summary>
        public string Reply { get; init; } = null!;
    }

    /// <summary>Projects accesses data from focus episodes.</summary>
    public sealed class AccessesRow
    {
        /// <summary>Gets the accessed.</summary>
        public string? Accessed { get; init; }
        /// <summary>Gets the sequence number.</summary>
        public long Seq { get; init; }
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
    }

    /// <summary>Projects working contexts data from focus episodes.</summary>
    public sealed class WorkingContextsRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the objective.</summary>
        public string Objective { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the level.</summary>
        public string Level { get; init; } = null!;
        /// <summary>Gets the size.</summary>
        public long Size { get; init; }
        /// <summary>Gets the cue.</summary>
        public string Cue { get; init; } = null!;
        /// <summary>Gets the visits.</summary>
        public long Visits { get; init; }
        /// <summary>Gets the last use.</summary>
        public string LastUse { get; init; } = null!;
        /// <summary>Gets the intervening.</summary>
        public long Intervening { get; init; }
        /// <summary>Gets the pending.</summary>
        public long Pending { get; init; }
    }

    /// <summary>Projects attention cues data from focus episodes.</summary>
    public sealed class AttentionCuesRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the objective.</summary>
        public string Objective { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the cue.</summary>
        public string Cue { get; init; } = null!;
        /// <summary>Gets the pending.</summary>
        public long Pending { get; init; }
        /// <summary>Gets the count.</summary>
        public long Count { get; init; }
        /// <summary>Gets the bytes.</summary>
        public long Bytes { get; init; }
    }

    /// <summary>Returns accesses for focus episodes.</summary>
    public abstract List<AccessesRow> Accesses(string id);
    /// <summary>Returns attention cues for focus episodes.</summary>
    public abstract List<AttentionCuesRow> AttentionCues(
        string? previous,
        int recentSubjects);
    /// <summary>Returns context history for focus episodes.</summary>
    public abstract List<ContextHistoryRow> ContextHistory(
        string id,
        long after,
        bool archive,
        bool pendingOnly);
    /// <summary>Returns emergency cue for focus episodes.</summary>
    public abstract List<string> EmergencyCue(string id, int pageLimit);
    /// <summary>Returns experiences for focus episodes.</summary>
    public abstract List<ExperiencesRow> Experiences(string id);
    /// <summary>Checks for matching event records in focus episodes.</summary>
    public abstract long? HasEvent(string eventId);
    /// <summary>Reads focus episodes data for attention.</summary>
    public abstract IEnumerable<AttentionRow> ReadAttention(string id, int limit);
    /// <summary>Reads focus episodes data for consolidate.</summary>
    public abstract object? ReadConsolidate(string events);
    /// <summary>Reads focus episodes data for discovery sources.</summary>
    public abstract object? ReadDiscoverySources(string events);
    /// <summary>Reads focus episodes data for offer reduction.</summary>
    public abstract object? ReadOfferReduction(string id);
    /// <summary>Reads focus episodes data for previous subject.</summary>
    public abstract object? ReadPreviousSubject(string thread);
    /// <summary>Reads focus episodes data for retained run.</summary>
    public abstract object? ReadRetainedRun(string id);
    /// <summary>Returns related episodes for focus episodes.</summary>
    public abstract List<RelatedEpisodesRow> RelatedEpisodes(
        string events,
        string topic,
        int limit);
    /// <summary>Replaces focus.</summary>
    public abstract List<string> ReplaceFocus(string id);
    /// <summary>Returns source edges for focus episodes.</summary>
    public abstract List<SourceEdgesRow> SourceEdges(string eventId);
    /// <summary>Returns working contexts for focus episodes.</summary>
    public abstract List<WorkingContextsRow> WorkingContexts(
        long limit,
        long offset,
        string? previous);
    /// <summary>Inserts focus episodes data for record episode.</summary>
    public abstract int InsertRecordEpisode(
        string eventId,
        string focus,
        string reply,
        string lastUse,
        string objective);
    /// <summary>Updates focus episodes data for reduce focus.</summary>
    public abstract int UpdateReduceFocus(string id, string next);
    /// <summary>Updates focus episodes data for replace focus.</summary>
    public abstract int UpdateReplaceFocus(string id, string events, string level);
    /// <summary>Updates focus episodes data for store representation.</summary>
    public abstract int UpdateStoreRepresentation(string id);
}
