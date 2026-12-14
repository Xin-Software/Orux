using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    /// <summary>Records a metric for the run after validating its name and value.</summary>
    public Metric RecordMetric(string owner, string run, string name, double value) => writer.Write(
        () =>
        {
            Get(owner, run);
            if (name.Length is 0 or > 48
                || !name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
                || !double.IsFinite(value))
                throw new ApiError(422, "invalid_metric");

            if (Convert.ToInt64(writer.Scalar("SELECT count(*) FROM metrics WHERE run=$0", run))
                >= 32)
                throw new ApiError(429, "metric_limit");

            writer.Changed(run);
            long seq = Convert.ToInt64(
                writer.Scalar("SELECT COALESCE(MAX(seq),0)+1 FROM metrics WHERE run=$0", run)
            );
            writer.Exec("INSERT INTO metrics VALUES($0,$1,$2,$3)", run, name, value, seq);
            return new Metric(name, value, seq);
        }
    );

    /// <summary>Lists the recorded metrics for the run in sequence order.</summary>
    public List<Metric> Metrics(string owner, string run)
    {
        lock (writer.Sync)
        {
            Get(owner, run);
            return writer.Rows(
                "SELECT name,value,seq FROM metrics WHERE run=$0 ORDER BY seq LIMIT 32",
                r => new Metric(r.GetString(0), r.GetDouble(1), r.GetInt64(2)),
                run
            );
        }
    }

    /// <summary>Returns a selected evidence section and its revision for the run.</summary>
    public object Inspect(string run, string section)
    {
        lock (writer.Sync)
        {
            string owner = writer.Scalar(
                "SELECT owner FROM runs WHERE id=$0",
                run
            ) as string ?? throw new ApiError(
                404,
                "unknown_run"
            );
            Evidence snapshot = Snapshot(run);
            object records = section switch
            {
                "trace" => Occurrences(owner, run, limit: 16),
                "tools" => ToolInvocations(owner, run),
                "metrics" => Metrics(owner, run),
                "usage" => snapshot.Usage,
                "budget" => snapshot.RemainingCalls,
                "history" => History(owner, Get(owner, run).Workflow, 8),
                _ => throw new ApiError(422, "unknown_evidence_section")
            };
            return new { snapshot.RecordRevision, snapshot.Incomplete, section, records };
        }
    }
}
