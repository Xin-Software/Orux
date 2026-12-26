using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ExecutionQueries
{
    /// <summary>Records a metric for the run after validating its name and value.</summary>
    public Metric RecordMetric(string owner, string run, string name, double value) => writer.Write(
        () =>
        {
            Runs.Get(owner, run);
            if (name.Length is 0 or > 48
                || !name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
                || !double.IsFinite(value))
                throw new ApiError(422, "invalid_metric");

            if (Convert.ToInt64(writer.Execution.Metrics.CountRun(run))
                >= 32)
                throw new ApiError(429, "metric_limit");

            writer.Changed(run);
            long seq = Convert.ToInt64(
                writer.Execution.Metrics.ReadRecordMetric(run));
            writer.Execution.Metrics.InsertRecordMetric(run, name, value, seq);
            return new Metric(name, value, seq);
        });

    /// <summary>Lists the recorded metrics for the run in sequence order.</summary>
    public List<Metric> Metrics(string owner, string run)
    {
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            return writer.Execution.Metrics.Metrics(run)
                .Select(r => new Metric(r.Name, r.Value, r.Seq)).ToList();
        }
    }

    /// <summary>Returns a selected evidence section and its revision for the run.</summary>
    public object Inspect(string run, string section)
    {
        lock (writer.Sync)
        {
            string owner = writer.Execution.Runs.GetOwnerById(run) as string ?? throw new ApiError(
                404,
                "unknown_run");
            Evidence snapshot = Snapshot(run);
            object records = section switch
            {
                "trace" => Occurrences(owner, run, limit: 16),
                "tools" => ToolInvocations(owner, run),
                "metrics" => Metrics(owner, run),
                "usage" => snapshot.Usage,
                "budget" => snapshot.RemainingCalls,
                "history" => History(owner, Runs.Get(owner, run).Workflow, 8),
                _ => throw new ApiError(422, "unknown_evidence_section")
            };
            return new { snapshot.RecordRevision, snapshot.Incomplete, section, records };
        }
    }
}
