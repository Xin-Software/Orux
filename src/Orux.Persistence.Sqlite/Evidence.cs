using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ExecutionQueries
{
    /// <summary>Returns execution evidence and the remaining call budget for a run.</summary>
    public Evidence Snapshot(string run)
    {
        lock (writer.Sync)
        {
            Usage usage = accounting.UsageForRun(run, true);
            Usage rootUsage = Calls.IsChild(run)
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

    /// <summary>Lists the annotations visible to the run owner in sequence order.</summary>
    public List<Annotation> Annotations(string owner, string run)
    {
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            return writer.Execution.Annotations.Annotations(run)
                .Select(r => new Annotation(r.Seq, r.Actor, r.Note)).ToList();
        }
    }

    /// <summary>Adds an annotation to a run owned by the given subject.</summary>
    public Annotation Annotate(string owner, string run, string note) => writer.Write(
        () =>
        {
            Catalog.Secrets.Reject(note);
            List<Annotation> prior = Annotations(owner, run);
            if (prior.Count == 32)
                throw new ApiError(429, "annotation_capacity");
            writer.Changed(run);
            long sequence = Convert.ToInt64(
                writer.Execution.Annotations.ReadAnnotate(run));
            writer.Execution.Annotations.InsertAnnotate(run, sequence, owner, note);
            return new Annotation(sequence, owner, note);
        });

    /// <summary>Lists recent runs for the given owner and workflow.</summary>
    public object History(string owner, string workflow, int limit)
    {
        Catalog.Version(workflow);
        if (limit is < 1 or > 32)
            throw new ApiError(422, "history_limit");
        lock (writer.Sync)
            return writer.Execution.Runs.History(owner, workflow, limit)
                .Select(r => new { runId = r.Id, state = r.State }).ToList();
    }
}
