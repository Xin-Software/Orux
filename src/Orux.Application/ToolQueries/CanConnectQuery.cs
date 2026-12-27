namespace Orux.Application.ToolQueries;

internal sealed record CanConnectQuery(string Run)
    : IQuery<bool>;

internal sealed class CanConnectHandler(
    ILedgerReader ledgerReader,
    LedgerToolOperations ledger)
    : ISyncQueryHandler<CanConnectQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CanConnectQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(ledger.Profiles.CommandProfile(run) != null);
    }
}
