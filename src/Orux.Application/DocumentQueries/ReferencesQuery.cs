namespace Orux.Application.DocumentQueries;

/// <summary>Requests references data.</summary>
public sealed record ReferencesQuery()
    : IQuery<object>;

internal sealed class ReferencesHandler(
    ReferencesReader reader) : IQueryHandler<ReferencesQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ReferencesQuery query, CancellationToken cancellation) =>
        Result<object>.Success(reader.Read(query));
}

internal sealed class ReferencesReader(DocumentTables documentTables,
    LedgerStorage writer)
{
    internal object Read(ReferencesQuery message)
    {
        lock (writer.Sync)
            return documentTables.ApprovedReferences.References()
                .Select(r => new { id = r.Id, revision = r.Revision }).ToList();
    }
}
