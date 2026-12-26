using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.RunQueries;

internal sealed record ListRunsQuery(string Owner)
    : IQuery<List<Run>>;

internal sealed class ListRunsHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<ListRunsQuery, List<Run>>
{
    /// <inheritdoc />
    public Result<List<Run>> Handle(ListRunsQuery message, CancellationToken cancellation)
    {
        string owner = message.Owner;
        lock (writer.Sync)
            return Result<List<Run>>.Success(executionTables.Runs.List(owner)
                .Select(r => ReadRun(r) with { ResultOmitted = r.Omitted }).ToList());
    }
}
