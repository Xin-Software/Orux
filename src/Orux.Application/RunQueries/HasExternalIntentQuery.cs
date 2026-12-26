namespace Orux.Application.RunQueries;

internal sealed record HasExternalIntentQuery(string Run)
    : IQuery<bool>;

internal sealed class HasExternalIntentHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer)
    : IQueryHandler<HasExternalIntentQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasExternalIntentQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(dispatchTables.External.GetKeyByRun(run) != null);
    }
}
