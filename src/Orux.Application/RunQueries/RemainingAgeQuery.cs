using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record RemainingAgeQuery(Run Run)
    : IQuery<TimeSpan>;

internal sealed class RemainingAgeHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    ExecutionLimits limits)
    : IQueryHandler<RemainingAgeQuery, TimeSpan>
{
    /// <inheritdoc />
    public Result<TimeSpan> Handle(RemainingAgeQuery message, CancellationToken cancellation)
    {
        Run run = message.Run;
        lock (ledgerReader.Sync)
        {
            string created =
                executionReader.ReadRemainingAge(run.RunId) as string ?? run.CreatedAt;
            return Result<TimeSpan>.Success(
                DateTimeOffset.Parse(created).AddSeconds(limits.RunAgeSeconds) -
                DateTimeOffset.UtcNow);
        }
    }
}
