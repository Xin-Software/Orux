using Orux.Core;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal sealed partial class DocumentRequests
{
    private DocumentDefinition Type(string owner, TypeRequest request) =>
        queries.Get<DocumentTypeQuery, DocumentDefinition>(
            new DocumentTypeQuery(owner, request.Name, request.Version)).Value;

    private StoredDocument Read(string owner, ReadRequest request) =>
        queries.Get<ReadDocumentQuery, StoredDocument>(
            new ReadDocumentQuery(owner, request.Id, request.Revision)).Value;

    private bool Forget(string owner, ForgetRequest request) =>
        commands.Send<ForgetDocumentCommand, bool>(
            new ForgetDocumentCommand(owner, request.Id, request.ExpectedRevision)).Value;

    internal static string Query(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 256)
            throw new ApiError(422, "invalid_query");
        return text;
    }

    private async Task<DocumentMatches> Search(
        string owner,
        SearchRequest request,
        CancellationToken cancellation)
    {
        string query = Query(request.Query);
        float[]? vector = request.Semantic && owner == Protocol.Owner
            ? await embeddings.Embed(query, cancellation) : null;
        var options = new FindDocuments(
            query,
            request.Personal,
            request.Name,
            embeddings.Model,
            vector,
            request.Follow);
        return queries.Get<SearchDocumentsQuery, DocumentMatches>(
            new SearchDocumentsQuery(owner, options),
            cancellation).Value;
    }
}
