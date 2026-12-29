using Orux.Core;

namespace Orux.Application.DocumentQueries;

/// <summary>Requests search documents data.</summary>
public sealed record SearchDocumentsQuery(string Owner, FindDocuments Options)
    : IQuery<DocumentMatches>, IPagedProjection;

internal sealed class SearchDocumentsHandler(DocumentSearchReader documents)
    : ISyncQueryHandler<SearchDocumentsQuery, DocumentMatches>
{
    /// <inheritdoc />
    public Xin.Libs.Results.Result<DocumentMatches> Handle(
        SearchDocumentsQuery request, CancellationToken cancellation)
    {
        FindDocuments query = request.Options;
        return Xin.Libs.Results.Result<DocumentMatches>.Success(documents.SearchDocuments(
            new(request.Owner, query.Personal, query.Name),
            query.Text,
            query.Model,
            query.Vector,
            query.Follow,
            cancellation));
    }
}
