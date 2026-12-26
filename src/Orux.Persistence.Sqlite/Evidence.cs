using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteExecutionRecords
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

internal sealed record SnapshotQuery(string Run)
    : IQuery<Evidence>;

internal sealed class SnapshotHandler(
    SqliteWriteContext writer,
    SqliteAccounting accounting,
    ExecutionLimits Limits,
    SqliteExecutionRecords ledger)
    : QueryHandler<SnapshotQuery, Evidence>
{
    /// <inheritdoc />
    protected override Evidence Execute(SnapshotQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
        {
            Usage usage = accounting.UsageForRun(run, true);
            Usage rootUsage = ledger.Calls.IsChild(run)
                ? accounting.UsageForRun(writer.BudgetRoot(run), true)
                : usage;
            long revision = Convert.ToInt64(
                writer.Execution.Runs.GetRecordRevisionById(run));
            long failures = Convert.ToInt64(
                writer.Dispatch.LocalCalls.ReadSnapshot(run));
            string? state = writer.Execution.Runs.GetStateById(run) as string;
            return new(
                revision,
                state != "completed",
                usage,
                Math.Max(0, Limits.Calls - rootUsage.Calls),
                failures);
        }
    }
}

internal sealed record AnnotationsQuery(string Owner, string Run)
    : IQuery<List<Annotation>>;

internal sealed class AnnotationsHandler(
    SqliteWriteContext writer,
    SqliteExecutionRecords ledger)
    : QueryHandler<AnnotationsQuery, List<Annotation>>
{
    /// <inheritdoc />
    protected override List<Annotation> Execute(AnnotationsQuery message)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return writer.Execution.Annotations.Annotations(message.Run)
                .Select(r => new Annotation(r.Seq, r.Actor, r.Note)).ToList();
        }
    }
}

internal sealed record AnnotateCommand(
    string Owner,
    string Run,
    string Note)
    : ICommand<Annotation>;

internal sealed class AnnotateHandler(
    Catalog Catalog,
    SqliteWriteContext writer,
    SqliteExecutionRecords ledger)
    : CommandHandler<AnnotateCommand, Annotation>
{
    /// <inheritdoc />
    protected override Annotation Execute(AnnotateCommand message)
    {
        string owner = message.Owner;
        string run = message.Run;
        string note = message.Note;
        Catalog.Secrets.Reject(note);
        List<Annotation> prior = ledger.Annotations(owner, run);
        if (prior.Count == 32)
            throw new ApiError(429, "annotation_capacity");
        writer.Changed(run);
        long sequence = Convert.ToInt64(
            writer.Execution.Annotations.ReadAnnotate(run));
        writer.Execution.Annotations.InsertAnnotate(run, sequence, owner, note);
        return new Annotation(sequence, owner, note);
    }
}

internal sealed record HistoryQuery(string Owner, string Workflow, int Limit) : IQuery<object>;

internal sealed class HistoryHandler(
    SqliteExecutionRecords ledger) : QueryHandler<HistoryQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(HistoryQuery request) =>
        ledger.ReadHistory(request.Owner, request.Workflow, request.Limit);
}
