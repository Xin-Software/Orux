using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ExternalDecisionQuery(
    string Run,
    string Key,
    string Checkpoint,
    string Digest)
    : IQuery<string?>;

internal sealed class ExternalDecisionHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer)
    : IQueryHandler<ExternalDecisionQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ExternalDecisionQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            (string Checkpoint, string Digest, string Outcome) existing =
                dispatchTables.ExternalDecisions.ExternalDecision(message.Run, message.Key)
                    .Select(r => (Checkpoint: r.Checkpoint, Digest: r.Digest, Outcome: r.Outcome))
                        .SingleOrDefault();
            if (existing.Outcome != null
                && (existing.Checkpoint != message.Checkpoint || existing.Digest != message.Digest))
                throw new ApiError(409, "idempotency_conflict");
            return Result<string?>.Success(existing.Outcome);
        }
    }
}
