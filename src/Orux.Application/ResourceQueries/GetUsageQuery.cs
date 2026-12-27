using Orux.Core;

namespace Orux.Application.ResourceQueries;

internal sealed record GetUsageQuery(
    string Owner,
    string Run,
    bool Inclusive)
    : IQuery<Usage>;

internal sealed class GetUsageHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    IUsageReader ledger)
    : IQueryHandler<GetUsageQuery, Usage>
{
    /// <inheritdoc />
    public Result<Usage> Handle(GetUsageQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            if (executionReader.ReadGetUsage(message.Run, message.Owner) == null)
                throw new ApiError(404, "unknown_run");
            return Result<Usage>.Success(ledger.UsageForRun(message.Run, message.Inclusive));
        }
    }
}
