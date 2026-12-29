using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record RecordMetricCommand(
    string Owner,
    string Run,
    string Name,
    double Value)
    : ICommand<Metric>;

internal sealed class RecordMetricHandler(
    IExecutionStore executionStore,
    IExecutionChanges changes,
    LedgerExecutionRecords ledger)
    : ISyncCommandHandler<RecordMetricCommand, Metric>
{
    /// <inheritdoc />
    public Result<Metric> Handle(RecordMetricCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string name = message.Name;
        double value = message.Value;
        ledger.Runs.Get(message.Owner, run);
        if (name.Length is 0 or > 48
            || !name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
            || !double.IsFinite(value))
            throw new ApiError(422, "invalid_metric");

        if (Convert.ToInt64(executionStore.CountRun(run))
            >= 32)
            throw new ApiError(429, "metric_limit");

        changes.Changed(run);
        long seq = Convert.ToInt64(
            executionStore.NextMetricSequence(run));
        executionStore.RecordMetric(run, name, value, seq);
        return Result<Metric>.Success(new Metric(name, value, seq));
    }
}
