namespace Orux.Application.Documents.Queries;

/// <summary>Requests recall personal data.</summary>
public sealed record RecallPersonalQuery(
    string Owner,
    string Query,
    int Limit)
    : IQuery<IReadOnlyList<StoredDocument>>;

internal sealed class RecallPersonalHandler(
    IDocumentReader documents)
    : ISyncQueryHandler<RecallPersonalQuery, IReadOnlyList<StoredDocument>>
{
    /// <inheritdoc />
    public Result<IReadOnlyList<StoredDocument>> Handle(
        RecallPersonalQuery message,
        CancellationToken cancellation)
    {
        return Result<IReadOnlyList<StoredDocument>>.Success(
            documents.MatchDocuments(new(message.Owner, true), message.Query, out _)
            .Select(id => documents.RequireDocument(message.Owner, id))
            .DistinctBy(document => document.RunId)
            .Take(Math.Clamp(message.Limit, 0, 10))
            .ToList());
    }
}
