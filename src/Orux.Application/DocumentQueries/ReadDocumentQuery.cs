using Orux.Core;

namespace Orux.Application.DocumentQueries;

/// <summary>Requests read document data.</summary>
public sealed record ReadDocumentQuery(
    string Owner,
    string Id,
    long? Revision)
    : IQuery<StoredDocument>;

internal sealed class ReadDocumentHandler(ILedgerReader ledgerReader, IDocumentReader reader)
    : ISyncQueryHandler<ReadDocumentQuery, StoredDocument>
{
    /// <inheritdoc />
    public Result<StoredDocument> Handle(ReadDocumentQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<StoredDocument>.Success(
                reader.ReadDocument(message.Owner, message.Id, message.Revision)
                    ?? throw new ApiError(404, "unknown_document"));
    }
}
