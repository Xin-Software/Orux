namespace Orux.Application.ToolExecution.Queries;

/// <summary>Reads tool artifact.</summary>
public sealed record ToolArtifactQuery(
    string Owner,
    string Run,
    string Id,
    long Offset)
    : IQuery<ArtifactSlice>;

internal sealed class ToolArtifactHandler(
    IRunReader runs,
    ToolOperationsReader ledger)
    : ISyncQueryHandler<ToolArtifactQuery, ArtifactSlice>
{
    /// <inheritdoc />
    public Result<ArtifactSlice> Handle(ToolArtifactQuery message, CancellationToken cancellation)
    {
        runs.RequireRun(message.Owner, message.Run);
        return Result<ArtifactSlice>.Success(
            ledger.ArtifactPage(message.Run, message.Id, message.Offset, 4096));
    }
}
