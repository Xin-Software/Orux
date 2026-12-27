namespace Orux.Application.ToolQueries;

internal sealed record WorkspaceQuery(string Run)
    : IQuery<string>;

internal sealed class WorkspaceHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<WorkspaceQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(WorkspaceQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<string>.Success((string)
                executionReader.ReadWorkspace(run)!);
    }
}
