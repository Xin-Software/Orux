namespace Orux.Application.ToolQueries;

internal sealed record WorkspaceQuery(string Run)
    : IQuery<string>;

internal sealed class WorkspaceHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<WorkspaceQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(WorkspaceQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<string>.Success((string)
                executionTables.Runs.ReadWorkspace(run)!);
    }
}
