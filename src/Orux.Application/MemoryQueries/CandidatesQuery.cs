using static Orux.Application.Ledger.MemoryRecallIndex;
using Orux.Core;

namespace Orux.Application.MemoryQueries;

/// <summary>Requests candidates data.</summary>
public sealed record CandidatesQuery(
    string Query,
    DocumentMatches Matches,
    int Limit)
    : IQuery<object>;

internal sealed class CandidatesHandler(
    ILedgerReader ledgerReader,
    MemoryRecallIndex ledger)
    : ISyncQueryHandler<CandidatesQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(CandidatesQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<object>.Success(new
            {
                message.Matches.SemanticComplete,
                Items = FitEvidence(
                    ledger.RankedEvidence(message.Query, message.Matches, message.Limit),
                    message.Limit * 3),
            });
    }
}
