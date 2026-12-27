using System.Text.Json;
using Orux.Core;

namespace Orux.Application.DocumentQueries;

/// <summary>Requests read document data.</summary>
public sealed record ReadDocumentQuery(
    string Owner,
    string Id,
    long? Revision)
    : IQuery<StoredDocument>;

internal sealed class ReadDocumentHandler(DocumentReader reader)
    : IQueryHandler<ReadDocumentQuery, StoredDocument>
{
    /// <inheritdoc />
    public Result<StoredDocument> Handle(
        ReadDocumentQuery message,
        CancellationToken cancellation) =>
        Result<StoredDocument>.Success(reader.Read(message));
}

internal sealed class DocumentReader(
    LedgerStorage writer,
    DocumentStore ledger)
{
    internal StoredDocument Read(ReadDocumentQuery message)
    {
        lock (writer.Sync)
            return ledger.Documents.ReadDocument(message.Owner, message.Id, message.Revision)
                .Select(r => new StoredDocument(
                    message.Id,
                    r.Run,
                    r.Revision,
                    r.Name,
                    r.Version,
                    JsonSerializer.Deserialize<JsonElement>(r.Payload),
                    JsonSerializer.Deserialize<DocumentLink[]>(r.Links)!,
                    r.Created,
                    r.Personal,
                    r.Evidence is null ? null : JsonSerializer.Deserialize<string[]>(r.Evidence!),
                    r.Citations is null ? null : JsonSerializer.Deserialize<SourceReference[]>(
                        r.Citations!))).SingleOrDefault() ?? throw new ApiError(
                            404,
                            "unknown_document");
    }
}
