namespace Orux.Application.Workflows.Queries;

/// <summary>Requests is published.</summary>
public sealed record IsPublishedQuery(string Id, string Version)
    : IQuery<bool>;

internal sealed class IsPublishedHandler(
    IWorkflowReader workflowReader)
    : ISyncQueryHandler<IsPublishedQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(IsPublishedQuery message, CancellationToken cancellation)
    {
        return Result<bool>.Success(
            workflowReader.IsPublished(message.Id, message.Version));
    }
}
