namespace Orux.Application.RunQueries;

internal sealed record HasExternalIntentQuery(string Run)
    : IQuery<bool>;

internal sealed class HasExternalIntentHandler(
    IDispatchReader dispatchReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<HasExternalIntentQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasExternalIntentQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(dispatchReader.GetKeyByRun(run) != null);
    }
}
