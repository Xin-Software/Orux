using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.RunQueries;

internal sealed record RunningRecoveriesQuery()
    : IQuery<List<Run>>;

internal sealed class RunningRecoveriesHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<RunningRecoveriesQuery, List<Run>>
{
    /// <inheritdoc />
    public Result<List<Run>> Handle(RunningRecoveriesQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<List<Run>>.Success(
                executionTables.Runs.RunningRecoveries().Select(ReadRun).ToList());
    }
}
