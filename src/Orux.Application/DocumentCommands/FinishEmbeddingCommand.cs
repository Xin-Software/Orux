using System.Text.Json;

namespace Orux.Application.DocumentCommands;

/// <summary>Requests the finish embedding operation.</summary>
public sealed record FinishEmbeddingCommand(
    EmbeddingJob Job,
    float[]? Vector)
    : ICommand<int>;

internal sealed class FinishEmbeddingHandler(DocumentTables documentTables)
    : ICommandHandler<FinishEmbeddingCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(FinishEmbeddingCommand message, CancellationToken cancellation)
    {
        EmbeddingJob job = message.Job;
        return Result<int>.Success(documentTables.DocumentEmbeddings.UpdateFinishEmbedding(
              job.Id,
              job.Revision,
              job.Hash,
              job.Model,
              message.Vector == null ? null : JsonSerializer.Serialize(message.Vector)));
    }
}
