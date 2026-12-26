namespace Orux.Application.RunQueries;

internal sealed record AmbiguousQuery(string Run)
    : IQuery<bool>;

internal sealed class AmbiguousHandler(
    LedgerStorage writer,
    LedgerAccounting accounting,
    ExecutionRecovery ledger)
    : IQueryHandler<AmbiguousQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AmbiguousQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(
                accounting.HasOpenAttempt(run) || ledger.AmbiguousEffects(run));
    }
}
