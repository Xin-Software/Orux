namespace Orux.Application.DocumentQueries;

internal sealed record ShellEvidenceQuery(string Text, long Offset) : IQuery<object>;

internal sealed class ShellEvidenceHandler(
    IMemoryReader memoryReader,
    ILedgerReader ledgerReader, DocumentLibrary documents)
    : ISyncQueryHandler<ShellEvidenceQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ShellEvidenceQuery request, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            List<string> matches = documents.MatchDocuments(
                new("local", true),
                request.Text,
                out _);
            return Result<object>.Success(new
            {
                notes = memoryReader.Search("local", request.Text, null, request.Offset, 4).Items,
                documents = matches.Skip((int)Math.Min(request.Offset, int.MaxValue))
                    .Take(4)
                    .Select(documents.Personal)
                    .Select(d => new { d.Id, d.Revision, d.Name, d.RunId, d.EvidenceEvents })
                    .ToArray(),
            });
        }
    }
}
