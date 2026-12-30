namespace Orux.Application.Runs.Queries;

internal sealed record ExternalDecisionQuery(
    string Run,
    string Key,
    string Checkpoint,
    string Digest)
    : IQuery<string?>;

internal sealed class ExternalDecisionHandler(
    IDispatchReader dispatchReader)
    : ISyncQueryHandler<ExternalDecisionQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ExternalDecisionQuery message, CancellationToken cancellation)
    {
        return Result<string?>.Success(dispatchReader.PriorDecision(
            message.Run,
            message.Key,
            message.Checkpoint,
            message.Digest));
    }
}

internal static class DecisionLookup
{
    internal static string? PriorDecision(
        this IDispatchReader reader,
        string run,
        string key,
        string checkpoint,
        string digest)
    {
        ExternalDecision? existing = reader.Decision(run, key);
        if (existing != null && !existing.Matches(checkpoint, digest))
            throw new ApiError(409, "idempotency_conflict");
        return existing?.Outcome;
    }
}
