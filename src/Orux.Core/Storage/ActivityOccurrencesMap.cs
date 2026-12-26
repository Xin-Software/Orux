namespace Orux.Core.Storage;

internal abstract class ActivityOccurrencesMap
{
    internal sealed class OccurrenceRow
    {
        internal string? Title { get; init; }
        internal string? ResultCase { get; init; }
        internal string? Behavior { get; init; }
        internal string? Completed { get; init; }
        internal string? Provenance { get; init; }
        internal string? Binding { get; init; }
        internal string Visit { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Block { get; init; } = null!;
        internal int Number { get; init; }
        internal string Status { get; init; } = null!;
        internal string Outcomes { get; init; } = null!;
        internal string Started { get; init; } = null!;
        internal string Updated { get; init; } = null!;
        internal double Duration { get; init; }
        internal int Activations { get; init; }
        internal string Phases { get; init; } = null!;
    }

    internal abstract List<string> ExecutionPressure(string run);
    internal abstract object? GetNumberByVisit(string visit);
    internal abstract object? GetRunByVisit(string visit);
    internal abstract List<string> ObjectiveProgress(string run);
    internal abstract List<OccurrenceRow> Occurrence(string run, string id);
    internal abstract List<OccurrenceRow> Occurrences(
        string run,
        long cursor,
        int pageLimit);
    internal abstract object? ReadExecutionPressure(string run);
    internal abstract object? ReadModelBinding(string? visit, string run);
    internal abstract object? ReadOccurrences(string run, string after);
    internal abstract int InsertBeginVisit(
        string run,
        string visit,
        string block,
        string title,
        string started);
    internal abstract int InsertRecordActivity(
        string run,
        string visit,
        string block,
        string started,
        string status,
        string? completed,
        double duration,
        int activations,
        string? title);
    internal abstract int UpdateRecordActivity(
        string run,
        string ownerOccurrence,
        string now,
        string path,
        string phase);
    internal abstract int UpdateRecordCompaction(string run, string visit, string compaction);
    internal abstract int UpdateRecordOccurrenceSemantics(
        string run,
        string visit,
        string contributions);
    internal abstract int SetBehavior(
        string run,
        string visit,
        string recovery);
    internal abstract int SetBinding(string run, string visit, string binding);
    internal abstract int AddOutcome(string run, string visit, string? value);
    internal abstract int SetContinuation(
        string run,
        string visit,
        string continuation);
    internal abstract int SetProvenanceField(
        string run,
        string visit,
        string path,
        string payload);
    internal abstract int UpdateRecordOperationalResult(
        string run,
        string visit,
        string kind,
        string behavior,
        string payload);
    internal abstract int UpdateRecordRefusal(
        string run,
        string? visit,
        int limit,
        int requested,
        string unit,
        long remaining);
    internal abstract int UpdateRecordWindow(
        string run,
        string visit,
        string attempt,
        int estimate,
        int? window);
}
