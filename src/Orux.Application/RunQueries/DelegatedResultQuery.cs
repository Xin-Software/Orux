namespace Orux.Application.RunQueries;

internal sealed record DelegatedResultQuery(string Run)
    : IQuery<string>;

internal sealed class DelegatedResultHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer)
    : IQueryHandler<DelegatedResultQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(DelegatedResultQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<string>.Success(dispatchTables.External.GetValueByRun(run) as string
                ?? throw new InvalidOperationException("missing_external_result"));
    }
}
