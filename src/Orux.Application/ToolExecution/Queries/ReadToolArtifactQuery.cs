namespace Orux.Application.ToolExecution.Queries;

internal sealed record ReadToolArtifactQuery(
    string Run,
    string Id,
    int Offset)
    : IQuery<string>;

internal sealed class ReadToolArtifactHandler(
    ToolOperationsReader ledger)
    : ISyncQueryHandler<ReadToolArtifactQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ReadToolArtifactQuery message, CancellationToken cancellation)
    {
        return Result<string>.Success(System.Text.Json.JsonSerializer.Serialize(
            ledger.ArtifactPage(message.Run, message.Id, message.Offset, 512)));
    }
}
