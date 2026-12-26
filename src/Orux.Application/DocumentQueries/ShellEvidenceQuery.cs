namespace Orux.Application.DocumentQueries;

internal sealed record ShellEvidenceQuery(string Text, long Offset) : IQuery<object>;

internal sealed class ShellEvidenceHandler(
    MemoryStore memoryStore,
    LedgerStorage writer, DocumentLibrary documents)
    : IQueryHandler<ShellEvidenceQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ShellEvidenceQuery request, CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            List<string> matches = documents.MatchDocuments(
                new("local", true),
                request.Text,
                out _);
            return Result<object>.Success(new
            {
                notes = memoryStore.Search("local", request.Text, null, request.Offset, 4).Items,
                documents = matches.Skip((int)Math.Min(request.Offset, int.MaxValue))
                    .Take(4)
                    .Select(documents.Personal)
                    .Select(d => new { d.Id, d.Revision, d.Name, d.RunId, d.EvidenceEvents })
                    .ToArray(),
            });
        }
    }
}
