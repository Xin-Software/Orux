namespace Orux.Application.Workflows.Queries;

/// <summary>Requests revision body.</summary>
public sealed record RevisionBodyQuery(string Version)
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
