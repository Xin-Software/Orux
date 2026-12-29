using Orux.Core;

namespace Orux.Application.DocumentQueries;

/// <summary>Requests document type data.</summary>
public sealed record DocumentTypeQuery(
    string Owner,
    string Name,
    long Version)
    : IQuery<DocumentDefinition>;

internal sealed class DocumentTypeHandler(
    IDocumentReader ledger)
    : ISyncQueryHandler<DocumentTypeQuery, DocumentDefinition>
{
    /// <inheritdoc />
    public Result<DocumentDefinition> Handle(
        DocumentTypeQuery message,
        CancellationToken cancellation)
    {
        return Result<DocumentDefinition>.Success(
            ledger.ReadDocumentType(message.Owner, message.Name, message.Version)
                ?? throw new ApiError(404, "unknown_definition"));
    }
}
