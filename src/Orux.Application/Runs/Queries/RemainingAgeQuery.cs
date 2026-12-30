namespace Orux.Application.Runs.Queries;

internal sealed record RemainingAgeQuery(Run Run)
    : IQuery<TimeSpan>;

internal sealed class RemainingAgeHandler(RunAgeReader age)
    : ISyncQueryHandler<RemainingAgeQuery, TimeSpan>
{
    /// <inheritdoc />
    public Result<TimeSpan> Handle(RemainingAgeQuery message, CancellationToken cancellation) =>
        Result<TimeSpan>.Success(age.Remaining(message.Run));
}

internal sealed class RunAgeReader(IRunMetadataReader metadata, ExecutionLimits limits)
{
    internal TimeSpan Remaining(Run run)
    {
        string created =
            metadata.ReadRemainingAge(run.RunId) ?? run.CreatedAt;
        return DateTimeOffset.Parse(created).AddSeconds(limits.RunAgeSeconds) -
            DateTimeOffset.UtcNow;
    }
}

/// <summary>Dispatches RemainingAge requests.</summary>
public static class RemainingAgeQueryExtensions
{
    /// <summary>Reads the RemainingAge projection.</summary>
    public static TimeSpan RemainingAge(this IQueryBus queries, Run run) =>
        queries.Get<RemainingAgeQuery, TimeSpan>(new(run)).Require();
}
