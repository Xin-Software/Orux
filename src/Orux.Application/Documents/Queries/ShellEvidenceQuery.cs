namespace Orux.Application.Documents.Queries;

internal sealed record ShellEvidenceQuery(string Text, long Offset) : IQuery<object>;

internal sealed class ShellEvidenceHandler(
    IMemoryReader memoryReader,
    IDocumentReader documents)
    : ISyncQueryHandler<ShellEvidenceQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ShellEvidenceQuery request, CancellationToken cancellation)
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
                .Select(id => documents.Personal(id))
                .Select(d => new { d.Id, d.Revision, d.Name, d.RunId, d.EvidenceEvents })
                .ToArray(),
        });
    }
}
