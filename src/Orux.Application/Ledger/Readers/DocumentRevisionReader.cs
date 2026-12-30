namespace Orux.Application.Ledger;

internal sealed class DocumentRevisionReader(
    IDocumentReader documentData)
{
    internal long? CurrentDocument(DocumentFilter filter, string id) =>
        documentData.CurrentDocument(filter, id);
}
