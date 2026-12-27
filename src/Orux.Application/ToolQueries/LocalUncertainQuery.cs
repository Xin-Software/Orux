namespace Orux.Application.ToolQueries;

internal sealed record LocalUncertainQuery(string Run)
    : IQuery<bool>;

internal sealed class LocalUncertainHandler(
    IDispatchReader dispatchReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<LocalUncertainQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(LocalUncertainQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(
                dispatchReader.ReadLocalUncertain(run) != null);
    }
}
