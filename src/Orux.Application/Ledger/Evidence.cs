using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Provides ledger execution records operations.</summary>
public sealed partial class LedgerExecutionRecords
{
    /// <summary>Returns execution evidence and the remaining call budget for a run.</summary>
    public Evidence Snapshot(string run) =>
        writer.Queries.Get<SnapshotQuery, Evidence>(
            new SnapshotQuery(run)).Require();

    /// <summary>Lists the annotations visible to the run owner in sequence order.</summary>
    public List<Annotation> Annotations(string owner, string run) =>
        writer.Queries.Get<AnnotationsQuery, List<Annotation>>(
            new AnnotationsQuery(owner, run)).Require();

    /// <summary>Adds an annotation to a run owned by the given subject.</summary>
    public Annotation Annotate(string owner, string run, string note) =>
        writer.Commands.Send<AnnotateCommand, Annotation>(
            new AnnotateCommand(owner, run, note)).Require();

    /// <summary>Lists recent runs for the given owner and workflow.</summary>
    public object History(string owner, string workflow, int limit) =>
        writer.Queries.Get<HistoryQuery, object>(new(owner, workflow, limit)).Require();
}
