using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteExecutionRecords
{
    /// <summary>Records a metric for the run after validating its name and value.</summary>
    public Metric RecordMetric(string owner, string run, string name, double value) =>
        writer.Commands.Send<RecordMetricCommand, Metric>(
            new RecordMetricCommand(owner, run, name, value)).Value;

    /// <summary>Lists the recorded metrics for the run in sequence order.</summary>
    public List<Metric> Metrics(string owner, string run) =>
        writer.Queries.Get<MetricsQuery, List<Metric>>(
            new MetricsQuery(owner, run)).Value;

    /// <summary>Returns a selected evidence section and its revision for the run.</summary>
    public object Inspect(string run, string section) =>
        writer.Queries.Get<InspectQuery, object>(
            new InspectQuery(run, section)).Value;
}

internal sealed record RecordMetricCommand(
    string Owner,
    string Run,
    string Name,
    double Value)
    : ICommand<Metric>;

internal sealed class RecordMetricHandler(
    SqliteWriteContext writer,
    SqliteExecutionRecords ledger)
    : CommandHandler<RecordMetricCommand, Metric>
{
    /// <inheritdoc />
    protected override Metric Execute(RecordMetricCommand message)
    {
        string run = message.Run;
        string name = message.Name;
        double value = message.Value;
        ledger.Runs.Get(message.Owner, run);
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
    }
}

internal sealed record MetricsQuery(string Owner, string Run)
    : IQuery<List<Metric>>;

internal sealed class MetricsHandler(
    SqliteWriteContext writer,
    SqliteExecutionRecords ledger)
    : QueryHandler<MetricsQuery, List<Metric>>
{
    /// <inheritdoc />
    protected override List<Metric> Execute(MetricsQuery message)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return writer.Execution.Metrics.Metrics(message.Run)
                .Select(r => new Metric(r.Name, r.Value, r.Seq)).ToList();
        }
    }
}

internal sealed record InspectQuery(string Run, string Section)
    : IQuery<object>;

internal sealed class InspectHandler(
    SqliteWriteContext writer,
    SqliteExecutionRecords ledger)
    : QueryHandler<InspectQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(InspectQuery message)
    {
        string run = message.Run;
        string section = message.Section;
        lock (writer.Sync)
        {
            string owner = writer.Execution.Runs.GetOwnerById(run) as string ?? throw new ApiError(
                404,
                "unknown_run");
            Evidence snapshot = ledger.Snapshot(run);
            object records = section switch
            {
                "trace" => ledger.Occurrences(owner, run, limit: 16),
                "tools" => ledger.ToolInvocations(owner, run),
                "metrics" => ledger.Metrics(owner, run),
                "usage" => snapshot.Usage,
                "budget" => snapshot.RemainingCalls,
                "history" => ledger.History(owner, ledger.Runs.Get(owner, run).Workflow, 8),
                _ => throw new ApiError(422, "unknown_evidence_section")
            };
            return new { snapshot.RecordRevision, snapshot.Incomplete, section, records };
        }
    }
}
