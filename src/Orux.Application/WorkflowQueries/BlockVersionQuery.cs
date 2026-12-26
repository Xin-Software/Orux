namespace Orux.Application.WorkflowQueries;

internal sealed record BlockVersionQuery(string Run)
    : IQuery<string>;

internal sealed class BlockVersionHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<BlockVersionQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(BlockVersionQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<string>.Success((string)executionTables.Runs.GetVersionById(run)!);
    }
}
