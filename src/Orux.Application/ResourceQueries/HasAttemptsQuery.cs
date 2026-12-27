namespace Orux.Application.ResourceQueries;

internal sealed record HasAttemptsQuery(string Run)
    : IQuery<bool>;

internal sealed class HasAttemptsHandler(
    ILedgerReader ledgerReader,
    IUsageReader ledger)
    : ISyncQueryHandler<HasAttemptsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasAttemptsQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(ledger.UsageForRun(run, false).Calls > 0);
    }
}
