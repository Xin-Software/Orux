namespace Orux.Application.Documents;

public sealed partial class DocumentLibrary
{
    internal StoredDocument ReadDocument(string owner, string id, long? revision = null) =>
        queries.Get<ReadDocumentQuery, StoredDocument>(
            new ReadDocumentQuery(owner, id, revision)).Require();
}
