using System.Text.Json;
using Orux.Core;

namespace Orux.Application.DocumentQueries;

/// <summary>Requests document type data.</summary>
public sealed record DocumentTypeQuery(
    string Owner,
    string Name,
    long Version)
    : IQuery<DocumentDefinition>;

internal sealed class DocumentTypeHandler(
    LedgerStorage writer,
    DocumentStore ledger)
    : IQueryHandler<DocumentTypeQuery, DocumentDefinition>
{
    /// <inheritdoc />
    public Result<DocumentDefinition> Handle(
        DocumentTypeQuery message,
        CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            string body =
                ledger.DocumentTypes.ReadDocumentType(
                    message.Owner,
                    message.Name,
                    message.Version) as string
                    ?? throw new ApiError(404, "unknown_definition");
            return Result<DocumentDefinition>.Success(
                JsonSerializer.Deserialize<DocumentDefinition>(body)!);
        }
    }
}
