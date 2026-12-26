using Orux.Core;

namespace Orux.Application.SessionQueries;

internal sealed record AllowsModelQuery(string Run, string Alias)
    : IQuery<bool>;

internal sealed class AllowsModelHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    Catalog Catalog)
    : IQueryHandler<AllowsModelQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AllowsModelQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<bool>.Success(
                executionTables.Runs.GetWorkflowById(message.Run) is string workflow &&
                Catalog.Models.Any(p => p.Id == message.Alias && p.Workflows.Contains(workflow)));
    }
}
