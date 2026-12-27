using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ExternalDecisionQuery(
    string Run,
    string Key,
    string Checkpoint,
    string Digest)
    : IQuery<string?>;

internal sealed class ExternalDecisionHandler(
    IDispatchReader dispatchReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<ExternalDecisionQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ExternalDecisionQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            ExternalDecision? existing = dispatchReader.Decision(message.Run, message.Key);
            if (existing != null && !existing.Matches(message.Checkpoint, message.Digest))
                throw new ApiError(409, "idempotency_conflict");
            return Result<string?>.Success(existing?.Outcome);
        }
    }
}
