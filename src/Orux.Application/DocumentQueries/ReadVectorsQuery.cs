using static Orux.Application.Ledger.DocumentLibrary;

namespace Orux.Application.DocumentQueries;

internal sealed record ReadVectorsQuery(
    DocumentFilter Filter,
    string Model,
    long Cursor,
    long Last)
    : IQuery<List<VectorPageEntry>>;

internal sealed class ReadVectorsHandler(
    IDocumentReader documentReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<ReadVectorsQuery, List<VectorPageEntry>>
{
    /// <inheritdoc />
    public Result<List<VectorPageEntry>> Handle(
        ReadVectorsQuery message,
        CancellationToken cancellation)
    {
        DocumentFilter filter = message.Filter;
        lock (ledgerReader.Sync)
            return Result<List<VectorPageEntry>>.Success(
                documentReader.ReadVectors(
                       filter.Owner,
                       filter.Personal,
                       filter.Name,
                       message.Model,
                       message.Cursor,
                       message.Last).Select(
                           r => new VectorPageEntry(r.Rowid, r.Id, r.Revision, r.Vector))
                           .ToList());
    }
}
