using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerExecutionRecords
{
    /// <summary>Records a metric for the run after validating its name and value.</summary>
    public Metric RecordMetric(string owner, string run, string name, double value) =>
        writer.Commands.Send<RecordMetricCommand, Metric>(
            new RecordMetricCommand(owner, run, name, value)).Require();

    /// <summary>Lists the recorded metrics for the run in sequence order.</summary>
    public List<Metric> Metrics(string owner, string run) =>
        writer.Queries.Get<MetricsQuery, List<Metric>>(
            new MetricsQuery(owner, run)).Require();

    /// <summary>Returns a selected evidence section and its revision for the run.</summary>
    public object Inspect(string run, string section) =>
        writer.Queries.Get<InspectQuery, object>(
            new InspectQuery(run, section)).Require();
}
