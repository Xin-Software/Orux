namespace Orux.Application.Runs.Queries;

internal sealed record KnownRemoteFailureQuery(string Run)
    : IQuery<bool>;

internal sealed class KnownRemoteFailureHandler(
    IRunMetadataReader metadata)
    : ISyncQueryHandler<KnownRemoteFailureQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(KnownRemoteFailureQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(metadata.HasExternalFailures(run));
    }
}
