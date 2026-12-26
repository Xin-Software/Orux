namespace Orux.Core.Storage;

internal abstract class FocusEpisodesMap
{
    internal sealed class SourceEdgesRow
    {
        internal string Kind { get; init; } = null!;
        internal string Target { get; init; } = null!;
    }

    internal sealed class ContextHistoryRow
    {
        internal long Seq { get; init; }
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal string Reply { get; init; } = null!;
        internal bool Processed { get; init; }
        internal bool Archived { get; init; }
        internal string Run { get; init; } = null!;
    }

    internal sealed class ExperiencesRow
    {
        internal string? Prediction { get; init; }
        internal string? Evaluation { get; init; }
        internal string? Observation { get; init; }
        internal string? DesiredOutcome { get; init; }
        internal long? Confidence { get; init; }
        internal string Event { get; init; } = null!;
        internal string Focus { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal string Excerpt { get; init; } = null!;
    }

    internal sealed class RelatedEpisodesRow
    {
        internal string Event { get; init; } = null!;
        internal string Focus { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal string Reply { get; init; } = null!;
        internal bool Truncated { get; init; }
    }

    internal sealed class AttentionRow
    {
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal string Reply { get; init; } = null!;
    }

    internal sealed class AccessesRow
    {
        internal string? Accessed { get; init; }
        internal long Seq { get; init; }
        internal string Event { get; init; } = null!;
    }

    internal sealed class WorkingContextsRow
    {
        internal string Id { get; init; } = null!;
        internal string Objective { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Level { get; init; } = null!;
        internal long Size { get; init; }
        internal string Cue { get; init; } = null!;
        internal long Visits { get; init; }
        internal string LastUse { get; init; } = null!;
        internal long Intervening { get; init; }
        internal long Pending { get; init; }
    }

    internal sealed class AttentionCuesRow
    {
        internal string Id { get; init; } = null!;
        internal string Objective { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Cue { get; init; } = null!;
        internal long Pending { get; init; }
        internal long Count { get; init; }
        internal long Bytes { get; init; }
    }

    internal abstract List<AccessesRow> Accesses(string id);
    internal abstract List<AttentionCuesRow> AttentionCues(
        string? previous,
        int recentSubjects);
    internal abstract List<ContextHistoryRow> ContextHistory(
        string id,
        long after,
        bool archive,
        bool pendingOnly);
    internal abstract List<string> EmergencyCue(string id, int pageLimit);
    internal abstract List<ExperiencesRow> Experiences(string id);
    internal abstract long? HasEvent(string eventId);
    internal abstract IEnumerable<AttentionRow> ReadAttention(string id, int limit);
    internal abstract object? ReadConsolidate(string events);
    internal abstract object? ReadDiscoverySources(string events);
    internal abstract object? ReadOfferReduction(string id);
    internal abstract object? ReadPreviousSubject(string thread);
    internal abstract object? ReadRetainedRun(string id);
    internal abstract List<RelatedEpisodesRow> RelatedEpisodes(
        string events,
        string topic,
        int limit);
    internal abstract List<string> ReplaceFocus(string id);
    internal abstract List<SourceEdgesRow> SourceEdges(string eventId);
    internal abstract List<WorkingContextsRow> WorkingContexts(
        long limit,
        long offset,
        string? previous);
    internal abstract int InsertRecordEpisode(
        string eventId,
        string focus,
        string reply,
        string lastUse,
        string objective);
    internal abstract int UpdateReduceFocus(string id, string next);
    internal abstract int UpdateReplaceFocus(string id, string events, string level);
    internal abstract int UpdateStoreRepresentation(string id);
}
