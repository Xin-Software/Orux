namespace Orux.Application.Documents.Queries;

/// <summary>Requests read document data.</summary>
public sealed record ReadDocumentQuery(
    string Owner,
    string Id,
    long? Revision)
    : IQuery<StoredDocument>;

internal sealed class ReadDocumentHandler(IDocumentReader reader)
    : ISyncQueryHandler<ReadDocumentQuery, StoredDocument>
{
    /// <inheritdoc />
    public Result<StoredDocument> Handle(ReadDocumentQuery message, CancellationToken cancellation)
    {
        return Result<StoredDocument>.Success(
            reader.RequireDocument(message.Owner, message.Id, message.Revision));
    }
}
