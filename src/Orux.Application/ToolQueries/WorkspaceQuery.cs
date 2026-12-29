namespace Orux.Application.ToolQueries;

internal sealed record WorkspaceQuery(string Run)
    : IQuery<string>;

internal sealed class WorkspaceHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<WorkspaceQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(WorkspaceQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<string>.Success((string)
            executionReader.ReadWorkspace(run)!);
    }
}
