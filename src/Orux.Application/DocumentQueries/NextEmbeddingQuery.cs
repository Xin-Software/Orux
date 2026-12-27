namespace Orux.Application.DocumentQueries;

/// <summary>Requests next embedding data.</summary>
public sealed record NextEmbeddingQuery(string Owner, string Model)
    : IQuery<EmbeddingJob?>;

internal sealed class NextEmbeddingHandler(
    DocumentTables documentTables,
    LedgerStorage writer)
    : IQueryHandler<NextEmbeddingQuery, EmbeddingJob?>
{
    /// <inheritdoc />
    public Result<EmbeddingJob?> Handle(NextEmbeddingQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<EmbeddingJob?>.Success(
                documentTables.Documents.NextEmbedding(message.Owner, message.Model)
                .Select(r => new EmbeddingJob(
                    r.Id,
                    r.Revision,
                    r.Hash,
                    message.Model,
                    r.Input)).SingleOrDefault());
    }
}
