using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DocumentLibrary
{
    internal StoredDocument ReadDocument(string owner, string id, long? revision = null) =>
        writer.Queries.Get<ReadDocumentQuery, StoredDocument>(
            new ReadDocumentQuery(owner, id, revision)).Value;
}
