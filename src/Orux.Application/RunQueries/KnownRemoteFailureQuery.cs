namespace Orux.Application.RunQueries;

internal sealed record KnownRemoteFailureQuery(string Run)
    : IQuery<bool>;

internal sealed class KnownRemoteFailureHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<KnownRemoteFailureQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(KnownRemoteFailureQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(executionTables.Runs.HasExternalFailures(run) != null);
    }
}
