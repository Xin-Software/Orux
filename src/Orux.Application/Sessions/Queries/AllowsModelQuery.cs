namespace Orux.Application.Sessions.Queries;

internal sealed record AllowsModelQuery(string Run, string Alias)
    : IQuery<bool>;

internal sealed class AllowsModelHandler(
    IRunMetadataReader metadata,
    Catalog Catalog)
    : ISyncQueryHandler<AllowsModelQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AllowsModelQuery message, CancellationToken cancellation)
    {
        return Result<bool>.Success(
            metadata.GetWorkflowById(message.Run) is string workflow &&
            Catalog.Models.Any(p => p.Id == message.Alias && p.Workflows.Contains(workflow)));
    }
}
