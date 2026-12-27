using Orux.Core;

namespace Orux.Application.DocumentQueries;

/// <summary>Requests search documents data.</summary>
public sealed record SearchDocumentsQuery(string Owner, FindDocuments Options)
    : IQuery<DocumentMatches>;

internal sealed class SearchDocumentsHandler(DocumentLibrary documents)
    : IQueryHandler<SearchDocumentsQuery, DocumentMatches>
{
    /// <inheritdoc />
    public Orux.Core.Messaging.Result<DocumentMatches> Handle(
        SearchDocumentsQuery request, CancellationToken cancellation)
    {
        FindDocuments query = request.Options;
        return Orux.Core.Messaging.Result<DocumentMatches>.Success(documents.SearchDocuments(
            new(request.Owner, query.Personal, query.Name),
            query.Text,
            query.Model,
            query.Vector,
            query.Follow,
            cancellation));
    }
}
