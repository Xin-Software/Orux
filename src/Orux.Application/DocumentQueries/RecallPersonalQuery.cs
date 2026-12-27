using Orux.Core;

namespace Orux.Application.DocumentQueries;

/// <summary>Requests recall personal data.</summary>
public sealed record RecallPersonalQuery(
    string Owner,
    string Query,
    int Limit)
    : IQuery<IReadOnlyList<StoredDocument>>;

internal sealed class RecallPersonalHandler(
    LedgerStorage writer,
    DocumentLibrary ledger)
    : IQueryHandler<RecallPersonalQuery, IReadOnlyList<StoredDocument>>
{
    /// <inheritdoc />
    public Result<IReadOnlyList<StoredDocument>> Handle(
        RecallPersonalQuery message,
        CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<IReadOnlyList<StoredDocument>>.Success(
                ledger.MatchDocuments(new(message.Owner, true), message.Query, out _)
                .Select(id => ledger.ReadDocument(message.Owner, id))
                .DistinctBy(document => document.RunId)
                .Take(Math.Clamp(message.Limit, 0, 10))
                .ToList());
    }
}
