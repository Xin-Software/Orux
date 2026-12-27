namespace Orux.Application.LearningQueries;

/// <summary>Requests resource pressure data.</summary>
public sealed record ResourcePressureQuery()
    : IQuery<object>;

internal sealed class ResourcePressureHandler(
    IBrainReader brainReader,
    IDiscoveryReader discoveryReader,
    IPromiseReader promiseReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<ResourcePressureQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ResourcePressureQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<object>.Success(new
            {
                scope = "installation",
                commitments = promiseReader.ReadResourcePressureCount(),
                nextReview = promiseReader.ReadResourcePressure(),
                inbox = brainReader.ReadResourcePressureCount(),
                waitingOperators = brainReader.ReadResourcePressure(),
                discovery = discoveryReader.ReadResourcePressure(),
                storage = new
                {
                    source = "SQLite",
                    allocatedPages = ledgerReader.PageCount,
                    reusablePages = ledgerReader.FreePages,
                    pageBytes = ledgerReader.PageSize,
                    maximumPages = ledgerReader.MaxPages,
                },
            });
    }
}
