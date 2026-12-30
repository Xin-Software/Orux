using Orux.Core;

namespace Orux.Application.Records;

internal sealed partial class ExecutionRecords
{
    /// <summary>Records a metric for the run after validating its name and value.</summary>
    public Metric RecordMetric(string owner, string run, string name, double value) =>
        commands.Send<RecordMetricCommand, Metric>(
            new RecordMetricCommand(owner, run, name, value)).Require();

    /// <summary>Lists the recorded metrics for the run in sequence order.</summary>
    public List<Metric> Metrics(string owner, string run) =>
        queries.Get<MetricsQuery, List<Metric>>(
            new MetricsQuery(owner, run)).Require();

    /// <summary>Returns a selected evidence section and its revision for the run.</summary>
    public object Inspect(string run, string section) =>
        queries.Get<InspectQuery, object>(
            new InspectQuery(run, section)).Require();
}
