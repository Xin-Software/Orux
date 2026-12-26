using Orux.Core;

namespace Orux.Application.ResourceQueries;

internal sealed record MetricsQuery(string Owner, string Run)
    : IQuery<List<Metric>>;

internal sealed class MetricsHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    LedgerExecutionRecords ledger)
    : IQueryHandler<MetricsQuery, List<Metric>>
{
    /// <inheritdoc />
    public Result<List<Metric>> Handle(MetricsQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<List<Metric>>.Success(executionTables.Metrics.Metrics(message.Run)
                .Select(r => new Metric(r.Name, r.Value, r.Seq)).ToList());
        }
    }
}
