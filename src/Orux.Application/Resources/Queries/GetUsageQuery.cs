namespace Orux.Application.Resources.Queries;

/// <summary>Reads usage.</summary>
public sealed record GetUsageQuery(
    string Owner,
    string Run,
    bool Inclusive)
    : IQuery<Usage>;

internal sealed class GetUsageHandler(
    IRunMetadataReader metadata,
    IUsageReader ledger)
    : ISyncQueryHandler<GetUsageQuery, Usage>
{
    /// <inheritdoc />
    public Result<Usage> Handle(GetUsageQuery message, CancellationToken cancellation)
    {
        if (!metadata.OwnsRun(message.Run, message.Owner))
            throw new ApiError(404, "unknown_run");
        return Result<Usage>.Success(ledger.UsageForRun(message.Run, message.Inclusive));
    }
}
