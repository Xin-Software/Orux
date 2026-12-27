using static Orux.Application.Ledger.BeliefRevision;
using System.Text.Json;

namespace Orux.Application.LearningQueries;

/// <summary>Requests beliefs data.</summary>
public sealed record BeliefsQuery(string Topic, long Offset)
    : IQuery<object[]>;

internal sealed class BeliefsHandler(BeliefsReader reader)
    : ISyncQueryHandler<BeliefsQuery, object[]>
{
    /// <inheritdoc />
    public Result<object[]> Handle(BeliefsQuery query, CancellationToken cancellation) =>
        Result<object[]>.Success(reader.Read(query));
}

internal sealed class BeliefsReader(IConversationReader conversationReader,
    ILedgerReader ledgerReader)
{
    internal object[] Read(BeliefsQuery message)
    {
        lock (ledgerReader.Sync)
            return conversationReader.Beliefs(
                       LearningPrefix.Length + 1,
                       message.Topic,
                       message.Offset).Select(row => (object)new
                       {
                           id = row.Id,
                           run = row.Run,
                           events = JsonSerializer.Deserialize<string[]>(row.Events),
                           belief = row.Belief,
                           opposed = JsonSerializer.Deserialize<string[]>(row.Opposed ?? "[]"),
                           state = row.State,
                       }).ToList().ToArray();
    }
}
