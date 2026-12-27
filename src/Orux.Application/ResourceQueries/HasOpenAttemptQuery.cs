namespace Orux.Application.ResourceQueries;

internal sealed record HasOpenAttemptQuery(string Run)
    : IQuery<bool>;

internal sealed class HasOpenAttemptHandler(
    ILedgerReader ledgerReader,
    IUsageReader ledger)
    : ISyncQueryHandler<HasOpenAttemptQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasOpenAttemptQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(ledger.UsageForRun(run, false).Unsettled > 0);
    }
}
