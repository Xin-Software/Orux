namespace Orux.Application.RunQueries;

internal sealed record AmbiguousQuery(string Run)
    : IQuery<bool>;

internal sealed class AmbiguousHandler(
    ILedgerReader ledgerReader,
    LedgerAccounting accounting,
    ExecutionRecovery ledger)
    : ISyncQueryHandler<AmbiguousQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AmbiguousQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(
                accounting.HasOpenAttempt(run) || ledger.AmbiguousEffects(run));
    }
}
