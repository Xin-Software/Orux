using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class DocumentLibrary(
    LedgerSession writer,
    Catalog Catalog)
{
    internal StoredDocument Personal(string id)
    {
        StoredDocument document = ReadDocument("local", id);
        return document.Personal ? document : throw new ApiError(403, "forbidden");
    }
}
