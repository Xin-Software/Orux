namespace Orux.Application.Persistence;

/// <summary>Reads activity projections.</summary>
public interface IActivityReader
{
    /// <summary>Returns execution pressure for activity occurrences.</summary>
    List<string> ExecutionPressureActivityOccurrences(string run);
    /// <summary>Gets number by visit.</summary>
    long? GetNumberByVisit(string visit);
    /// <summary>Gets run by visit.</summary>
    string? GetRunByVisit(string visit);
    /// <summary>Returns objective progress for activity occurrences.</summary>
    List<string> ObjectiveProgressActivityOccurrences(string run);
    /// <summary>Returns occurrence for activity occurrences.</summary>
    List<OccurrenceProjection> Occurrence(string run, string id);
    /// <summary>Returns occurrences for activity occurrences.</summary>
    List<OccurrenceProjection> Occurrences(
        string run,
        long cursor,
        int pageLimit);
    /// <summary>Reads activity occurrences data for execution pressure.</summary>
    string? ReadExecutionPressure(string run);
    /// <summary>Reads activity occurrences data for model binding.</summary>
    string? ReadModelBinding(string? visit, string run);
    /// <summary>Reads activity occurrences data for occurrences.</summary>
    long? ReadOccurrences(string run, string after);
}

/// <summary>Persists activity changes in the command transaction.</summary>
public interface IActivityStore : IActivityReader
{
    /// <summary>Begin visit.</summary>
    void BeginVisit(
        string run,
        string visit,
        string block,
        string title,
        string started);
    /// <summary>Start activity.</summary>
    void StartActivity(
        string run,
        string visit,
        string block,
        string started,
        string status,
        string? completed,
        double duration,
        int activations,
        string? title);
    /// <summary>Finish activity.</summary>
    void FinishActivity(
        string run,
        string ownerOccurrence,
        string now,
        string path,
        string phase);
    /// <summary>Record compaction.</summary>
    void RecordCompaction(string run, string visit, string compaction);
    /// <summary>Record semantics.</summary>
    void RecordSemantics(
        string run,
        string visit,
        string contributions);
    /// <summary>Sets behavior.</summary>
    void SetBehavior(
        string run,
        string visit,
        string recovery);
    /// <summary>Sets binding.</summary>
    void SetBinding(string run, string visit, string binding);
    /// <summary>Adds outcome.</summary>
    void AddOutcome(string run, string visit, string? value);
    /// <summary>Sets continuation.</summary>
    void SetContinuation(
        string run,
        string visit,
        string continuation);
    /// <summary>Sets provenance field.</summary>
    void SetProvenanceField(
        string run,
        string visit,
        string path,
        string payload);
    /// <summary>Record operational result.</summary>
    int RecordOperationalResult(
        string run,
        string visit,
        string kind,
        string behavior,
        string payload);
    /// <summary>Record refusal.</summary>
    void RecordRefusal(
        string run,
        string? visit,
        int limit,
        int requested,
        string unit,
        long remaining);
    /// <summary>Record window.</summary>
    void RecordWindow(
        string run,
        string visit,
        string attempt,
        int estimate,
        int? window);
}
