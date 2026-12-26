namespace Orux.Application.RunQueries;

internal sealed record IsCancellingQuery(string Run)
    : IQuery<bool>;

internal sealed class IsCancellingHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<IsCancellingQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(IsCancellingQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(executionTables.Runs.GetStateById(run) as string ==
                "cancelling");
    }
}
