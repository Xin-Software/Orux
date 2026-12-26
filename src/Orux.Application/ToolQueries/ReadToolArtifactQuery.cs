namespace Orux.Application.ToolQueries;

internal sealed record ReadToolArtifactQuery(
    string Run,
    string Id,
    int Offset)
    : IQuery<string>;

internal sealed class ReadToolArtifactHandler(
    LedgerStorage writer,
    LedgerToolOperations ledger)
    : IQueryHandler<ReadToolArtifactQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ReadToolArtifactQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<string>.Success(System.Text.Json.JsonSerializer.Serialize(
                ledger.ArtifactPage(message.Run, message.Id, message.Offset, 512)));
    }
}
