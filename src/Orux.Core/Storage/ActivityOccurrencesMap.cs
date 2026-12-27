namespace Orux.Core.Storage;

/// <summary>Defines storage operations for activity occurrences.</summary>
public abstract class ActivityOccurrencesMap
{
    /// <summary>Projects occurrence data from activity occurrences.</summary>
    public sealed class OccurrenceRow
    {
        /// <summary>Gets the title.</summary>
        public string? Title { get; init; }
        /// <summary>Gets the result case.</summary>
        public string? ResultCase { get; init; }
        /// <summary>Gets the behavior.</summary>
        public string? Behavior { get; init; }
        /// <summary>Gets the completed.</summary>
        public string? Completed { get; init; }
        /// <summary>Gets the provenance.</summary>
        public string? Provenance { get; init; }
        /// <summary>Gets the binding.</summary>
        public string? Binding { get; init; }
        /// <summary>Gets the visit.</summary>
        public string Visit { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the block.</summary>
        public string Block { get; init; } = null!;
        /// <summary>Gets the number.</summary>
        public int Number { get; init; }
        /// <summary>Gets the status.</summary>
        public string Status { get; init; } = null!;
        /// <summary>Gets the outcomes.</summary>
        public string Outcomes { get; init; } = null!;
        /// <summary>Gets the started.</summary>
        public string Started { get; init; } = null!;
        /// <summary>Gets the updated.</summary>
        public string Updated { get; init; } = null!;
        /// <summary>Gets the duration.</summary>
        public double Duration { get; init; }
        /// <summary>Gets the activations.</summary>
        public int Activations { get; init; }
        /// <summary>Gets the phases.</summary>
        public string Phases { get; init; } = null!;
    }

    /// <summary>Returns execution pressure for activity occurrences.</summary>
    public abstract List<string> ExecutionPressure(string run);
    /// <summary>Gets number by visit.</summary>
    public abstract object? GetNumberByVisit(string visit);
    /// <summary>Gets run by visit.</summary>
    public abstract object? GetRunByVisit(string visit);
    /// <summary>Returns objective progress for activity occurrences.</summary>
    public abstract List<string> ObjectiveProgress(string run);
    /// <summary>Returns occurrence for activity occurrences.</summary>
    public abstract List<OccurrenceRow> Occurrence(string run, string id);
    /// <summary>Returns occurrences for activity occurrences.</summary>
    public abstract List<OccurrenceRow> Occurrences(
        string run,
        long cursor,
        int pageLimit);
    /// <summary>Reads activity occurrences data for execution pressure.</summary>
    public abstract object? ReadExecutionPressure(string run);
    /// <summary>Reads activity occurrences data for model binding.</summary>
    public abstract object? ReadModelBinding(string? visit, string run);
    /// <summary>Reads activity occurrences data for occurrences.</summary>
    public abstract object? ReadOccurrences(string run, string after);
    /// <summary>Inserts activity occurrences data for begin visit.</summary>
    public abstract int InsertBeginVisit(
        string run,
        string visit,
        string block,
        string title,
        string started);
    /// <summary>Inserts activity occurrences data for record activity.</summary>
    public abstract int InsertRecordActivity(
        string run,
        string visit,
        string block,
        string started,
        string status,
        string? completed,
        double duration,
        int activations,
        string? title);
    /// <summary>Updates activity occurrences data for record activity.</summary>
    public abstract int UpdateRecordActivity(
        string run,
        string ownerOccurrence,
        string now,
        string path,
        string phase);
    /// <summary>Updates activity occurrences data for record compaction.</summary>
    public abstract int UpdateRecordCompaction(string run, string visit, string compaction);
    /// <summary>Updates activity occurrences data for record occurrence semantics.</summary>
    public abstract int UpdateRecordOccurrenceSemantics(
        string run,
        string visit,
        string contributions);
    /// <summary>Sets behavior.</summary>
    public abstract int SetBehavior(
        string run,
        string visit,
        string recovery);
    /// <summary>Sets binding.</summary>
    public abstract int SetBinding(string run, string visit, string binding);
    /// <summary>Adds outcome.</summary>
    public abstract int AddOutcome(string run, string visit, string? value);
    /// <summary>Sets continuation.</summary>
    public abstract int SetContinuation(
        string run,
        string visit,
        string continuation);
    /// <summary>Sets provenance field.</summary>
    public abstract int SetProvenanceField(
        string run,
        string visit,
        string path,
        string payload);
    /// <summary>Updates activity occurrences data for record operational result.</summary>
    public abstract int UpdateRecordOperationalResult(
        string run,
        string visit,
        string kind,
        string behavior,
        string payload);
    /// <summary>Updates activity occurrences data for record refusal.</summary>
    public abstract int UpdateRecordRefusal(
        string run,
        string? visit,
        int limit,
        int requested,
        string unit,
        long remaining);
    /// <summary>Updates activity occurrences data for record window.</summary>
    public abstract int UpdateRecordWindow(
        string run,
        string visit,
        string attempt,
        int estimate,
        int? window);
}
