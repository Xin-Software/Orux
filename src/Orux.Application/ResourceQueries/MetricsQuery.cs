using Orux.Core;

namespace Orux.Application.ResourceQueries;

internal sealed record MetricsQuery(string Owner, string Run)
    : IQuery<List<Metric>>;

internal sealed class MetricsHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    LedgerExecutionRecords ledger)
    : ISyncQueryHandler<MetricsQuery, List<Metric>>
{
    /// <inheritdoc />
    public Result<List<Metric>> Handle(MetricsQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<List<Metric>>.Success(executionReader.Metrics(message.Run)
                .Select(r => new Metric(r.Name, r.Value, r.Seq)).ToList());
        }
    }
}
