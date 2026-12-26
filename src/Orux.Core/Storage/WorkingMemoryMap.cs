namespace Orux.Core.Storage;

internal abstract class WorkingMemoryMap
{
    internal sealed class ContextHistoryRow
    {
        internal string Objective { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Level { get; init; } = null!;
        internal string Cue { get; init; } = null!;
    }

    internal sealed class FindSubjectsRow
    {
        internal string Id { get; init; } = null!;
        internal string Objective { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Cue { get; init; } = null!;
    }

    internal sealed class OlderSubjectsRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Level { get; init; } = null!;
        internal long Visits { get; init; }
        internal string LastUse { get; init; } = null!;
        internal long Pending { get; init; }
        internal bool HasObligations { get; init; }
    }

    internal abstract List<ContextHistoryRow> ContextHistory(string id, bool archive);
    internal abstract List<FindSubjectsRow> FindSubjects(string query, long offset);
    internal abstract object? GetLevelById(string id);
    internal abstract object? GetRevisionById(string id);
    internal abstract List<OlderSubjectsRow> OlderSubjects(
        string? previous,
        int recentSubjects);
    internal abstract object? ReadAttention(string id);
    internal abstract object? ReadEmergencyCue(string id);
    internal abstract long? ReadOverCapacity(long contexts, long detailBytes);
    internal abstract object? ReadSubjectCount();
    internal abstract long? ReadVerifyReplacement(string id, long expected);
    internal abstract int InsertEnsureSubject(string id, string objective, string lastUse);
    internal abstract int UpdateStoreRepresentation(string id, string level, string summary);
}
