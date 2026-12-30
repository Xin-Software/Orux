namespace Orux.Application.ToolExecution.Queries;

internal sealed record WorkspaceQuery(string Run)
    : IQuery<string>;

internal sealed class WorkspaceHandler(
    IRunMetadataReader metadata)
    : ISyncQueryHandler<WorkspaceQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(WorkspaceQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<string>.Success((string)
            metadata.ReadWorkspace(run)!);
    }
}
