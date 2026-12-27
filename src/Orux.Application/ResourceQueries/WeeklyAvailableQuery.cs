namespace Orux.Application.ResourceQueries;

internal sealed record WeeklyAvailableQuery()
    : IQuery<bool>;

internal sealed class WeeklyAvailableHandler(
    ILedgerReader ledgerReader,
    LedgerAccounting ledger)
    : ISyncQueryHandler<WeeklyAvailableQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(WeeklyAvailableQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<bool>.Success(ledger.Limits.Weekly is not { } policy
                || ledger.ReadBalance(ledger.Period()).Restriction(policy) == null);
    }
}
