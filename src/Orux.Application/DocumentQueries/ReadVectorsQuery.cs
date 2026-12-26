using static Orux.Application.Ledger.DocumentLibrary;

namespace Orux.Application.DocumentQueries;

internal sealed record ReadVectorsQuery(
    DocumentFilter Filter,
    string Model,
    long Cursor,
    long Last)
    : IQuery<List<VectorPageEntry>>;

internal sealed class ReadVectorsHandler(
    DocumentTables documentTables,
    LedgerStorage writer)
    : IQueryHandler<ReadVectorsQuery, List<VectorPageEntry>>
{
    /// <inheritdoc />
    public Result<List<VectorPageEntry>> Handle(
        ReadVectorsQuery message,
        CancellationToken cancellation)
    {
        DocumentFilter filter = message.Filter;
        lock (writer.Sync)
            return Result<List<VectorPageEntry>>.Success(
                documentTables.DocumentEmbeddings.ReadVectors(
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
