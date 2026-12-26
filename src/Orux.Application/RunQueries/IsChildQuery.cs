namespace Orux.Application.RunQueries;

internal sealed record IsChildQuery(string Run)
    : IQuery<bool>;

internal sealed class IsChildHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<IsChildQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(IsChildQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(executionTables.Invocations.HasChild(run) != null);
    }
}
