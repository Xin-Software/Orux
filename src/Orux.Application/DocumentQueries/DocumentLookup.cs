using Orux.Core;

namespace Orux.Application.DocumentQueries;

internal static class DocumentLookup
{
    internal static StoredDocument RequireDocument(
        this IDocumentReader reader, string owner, string id, long? revision = null) =>
        reader.ReadDocument(owner, id, revision) ?? throw new ApiError(404, "unknown_document");

    internal static StoredDocument Personal(this IDocumentReader reader, string id)
    {
        StoredDocument document = reader.RequireDocument("local", id);
        return document.Personal ? document : throw new ApiError(403, "forbidden");
    }

    internal static long? CurrentDocument(
        this IDocumentReader documents, DocumentFilter filter, string id) =>
        (long?)documents.ReadCurrentDocument(
                                filter.Owner,
                                filter.Personal,
                                filter.Name,
                                id);

    internal static List<string> MatchDocuments(
        this IDocumentReader documents,
        DocumentFilter filter,
        string query,
        out int exact)
    {
        List<string> ids = documents.MatchDocumentsId(
                               filter.Owner,
                               filter.Personal,
                               filter.Name,
                               query);
        exact = ids.Count;
        string terms = string.Join(
            " OR ",
            DocumentLibrary.DocumentWords().Matches(query).Select(m => m.Value)
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(32).Select(word => $"\"{word}\""));
        if (terms.Length != 0)
            ids.AddRange(
                documents.MatchDocuments(
                    filter.Owner,
                    filter.Personal,
                    filter.Name,
                    terms));
        return ids;
    }
}
