namespace Orux.Application.DocumentQueries;

/// <summary>Requests next embedding data.</summary>
public sealed record NextEmbeddingQuery(string Owner, string Model)
    : IQuery<EmbeddingJob?>;

internal sealed class NextEmbeddingHandler(
    IDocumentReader documentReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<NextEmbeddingQuery, EmbeddingJob?>
{
    /// <inheritdoc />
    public Result<EmbeddingJob?> Handle(NextEmbeddingQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<EmbeddingJob?>.Success(
                documentReader.NextEmbedding(message.Owner, message.Model)
                .Select(r => new EmbeddingJob(
                    r.Id,
                    r.Revision,
                    r.Hash,
                    message.Model,
                    r.Input)).SingleOrDefault());
    }
}
