namespace Orux.Application.WorkflowQueries;

internal sealed record RevisionBodyQuery(string Version)
    : IQuery<string?>;

internal sealed class RevisionBodyHandler(
    IWorkflowReader workflowReader)
    : ISyncQueryHandler<RevisionBodyQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(RevisionBodyQuery message, CancellationToken cancellation)
    {
        string version = message.Version;
        return Result<string?>.Success(
            workflowReader.GetBodyByVersion(version));
    }
}
