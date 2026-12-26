using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DocumentLibrary(
    SqliteWriteContext writer,
    Catalog Catalog)
{
    internal StoredDocument Personal(string id)
    {
        StoredDocument document = ReadDocument("local", id);
        return document.Personal ? document : throw new ApiError(403, "forbidden");
    }
}
