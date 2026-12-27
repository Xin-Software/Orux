using Orux.Core;

namespace Orux.Application.SessionQueries;

internal sealed record AllowsModelQuery(string Run, string Alias)
    : IQuery<bool>;

internal sealed class AllowsModelHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    Catalog Catalog)
    : ISyncQueryHandler<AllowsModelQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AllowsModelQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<bool>.Success(
                executionReader.GetWorkflowById(message.Run) is string workflow &&
                Catalog.Models.Any(p => p.Id == message.Alias && p.Workflows.Contains(workflow)));
    }
}
