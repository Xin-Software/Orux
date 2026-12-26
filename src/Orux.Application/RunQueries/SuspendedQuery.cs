using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.RunQueries;

internal sealed record SuspendedQuery()
    : IQuery<List<Run>>;

internal sealed class SuspendedHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<SuspendedQuery, List<Run>>
{
    /// <inheritdoc />
    public Result<List<Run>> Handle(SuspendedQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<List<Run>>.Success(
                executionTables.Runs.Suspended().Select(ReadRun).ToList());
    }
}
