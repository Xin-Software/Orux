namespace Orux.Application.Runs.Queries;

internal sealed record CancellationOutcomeQuery(string Run)
    : IQuery<string>;

internal sealed class CancellationOutcomeHandler(
    AmbiguityReader ambiguity,
    IRunMetadataReader metadata)
    : ISyncQueryHandler<CancellationOutcomeQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(CancellationOutcomeQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (metadata.HasExternalFailures(run))
            return Result<string>.Success("failed");

        if (metadata.HasRemoteCancellations(run))
            return Result<string>.Success("cancelled");

        return Result<string>.Success(ambiguity.Ambiguous(run) ? "uncertain" : "cancelled");
    }
}

/// <summary>Dispatches CancellationOutcome requests.</summary>
public static class CancellationOutcomeQueryExtensions
{
    /// <summary>Reads the CancellationOutcome projection.</summary>
    public static string CancellationOutcome(this IQueryBus queries, string run) =>
        queries.Get<CancellationOutcomeQuery, string>(new(run)).Require();
}
