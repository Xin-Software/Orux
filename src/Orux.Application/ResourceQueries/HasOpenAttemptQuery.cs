namespace Orux.Application.ResourceQueries;

internal sealed record HasOpenAttemptQuery(string Run)
    : IQuery<bool>;

internal sealed class HasOpenAttemptHandler(
    IUsageReader ledger)
    : ISyncQueryHandler<HasOpenAttemptQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasOpenAttemptQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(ledger.UsageForRun(run, false).Unsettled > 0);
    }
}
