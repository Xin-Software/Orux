namespace Orux.Application.DocumentQueries;

/// <summary>Requests references data.</summary>
public sealed record ReferencesQuery()
    : IQuery<object>;

internal sealed class ReferencesHandler(
    ReferencesReader reader) : ISyncQueryHandler<ReferencesQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ReferencesQuery query, CancellationToken cancellation) =>
        Result<object>.Success(reader.Read(query));
}

internal sealed class ReferencesReader(IDocumentReader documentReader,
    ILedgerReader ledgerReader)
{
    internal object Read(ReferencesQuery message)
    {
        lock (ledgerReader.Sync)
            return documentReader.References()
                .Select(r => new { id = r.Id, revision = r.Revision }).ToList();
    }
}
