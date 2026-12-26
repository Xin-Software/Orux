namespace Orux.Application.RunQueries;

internal sealed record HasDelegatedResultQuery(string Run)
    : IQuery<bool>;

internal sealed class HasDelegatedResultHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer)
    : IQueryHandler<HasDelegatedResultQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasDelegatedResultQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(dispatchTables.External.GetValueByRun(run) is string);
    }
}
