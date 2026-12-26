namespace Orux.Application.ToolQueries;

internal sealed record LocalUncertainQuery(string Run)
    : IQuery<bool>;

internal sealed class LocalUncertainHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer)
    : IQueryHandler<LocalUncertainQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(LocalUncertainQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(
                dispatchTables.LocalIntents.ReadLocalUncertain(run) != null);
    }
}
