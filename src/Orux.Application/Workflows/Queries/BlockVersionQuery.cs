namespace Orux.Application.Workflows.Queries;

internal sealed record BlockVersionQuery(string Run)
    : IQuery<string>;

internal sealed class BlockVersionHandler(
    IRunMetadataReader metadata)
    : ISyncQueryHandler<BlockVersionQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(BlockVersionQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<string>.Success((string)metadata.GetVersionById(run)!);
    }
}
