namespace Orux.Application.Learning.Queries;

/// <summary>Requests resource pressure data.</summary>
public sealed record ResourcePressureQuery()
    : IQuery<object>;

internal sealed class ResourcePressureHandler(
    IBrainReader brainReader,
    IDiscoveryReader discoveryReader,
    IPromiseReader promiseReader,
    IStorageStatistics statistics)
    : ISyncQueryHandler<ResourcePressureQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ResourcePressureQuery message, CancellationToken cancellation)
    {
        return Result<object>.Success(new
        {
            scope = "installation",
            commitments = promiseReader.ReadResourcePressureCount(),
            nextReview = promiseReader.ReadResourcePressure(),
            inbox = brainReader.ReadResourcePressureCount(),
            waitingOperators = brainReader.ReadResourcePressure(),
            discovery = discoveryReader.ReadResourcePressure(),
            storage = statistics.Read(),
        });
    }
}
