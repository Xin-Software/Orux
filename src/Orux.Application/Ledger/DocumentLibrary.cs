using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class DocumentLibrary
{
    private readonly LedgerSession writer;
    private readonly Catalog Catalog;

    internal DocumentLibrary(
        LedgerSession writer,
        Catalog Catalog)
    {
        this.writer = writer;
        this.Catalog = Catalog;
    }

    internal StoredDocument Personal(string id)
    {
        StoredDocument document = ReadDocument("local", id);
        return document.Personal ? document : throw new ApiError(403, "forbidden");
    }
}
