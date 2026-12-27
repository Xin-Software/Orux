using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Provides ledger execution records operations.</summary>
public sealed partial class LedgerExecutionRecords
{
    /// <summary>Returns execution evidence and the remaining call budget for a run.</summary>
    public Evidence Snapshot(string run) =>
        writer.Queries.Get<SnapshotQuery, Evidence>(
            new SnapshotQuery(run)).Value;

    /// <summary>Lists the annotations visible to the run owner in sequence order.</summary>
    public List<Annotation> Annotations(string owner, string run) =>
        writer.Queries.Get<AnnotationsQuery, List<Annotation>>(
            new AnnotationsQuery(owner, run)).Value;

    /// <summary>Adds an annotation to a run owned by the given subject.</summary>
    public Annotation Annotate(string owner, string run, string note) =>
        writer.Commands.Send<AnnotateCommand, Annotation>(
            new AnnotateCommand(owner, run, note)).Value;

    /// <summary>Lists recent runs for the given owner and workflow.</summary>
    public object History(string owner, string workflow, int limit) =>
        writer.Queries.Get<HistoryQuery, object>(new HistoryQuery(owner, workflow, limit)).Value;

    internal object ReadHistory(string owner, string workflow, int limit)
    {
        Catalog.Version(workflow);
        if (limit is < 1 or > 32)
            throw new ApiError(422, "history_limit");
        lock (writer.Sync)
            return writer.Execution.Runs.History(owner, workflow, limit)
                .Select(r => new { runId = r.Id, state = r.State }).ToList();
    }
}
