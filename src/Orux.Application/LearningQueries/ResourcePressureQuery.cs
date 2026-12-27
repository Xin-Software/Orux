namespace Orux.Application.LearningQueries;

/// <summary>Requests resource pressure data.</summary>
public sealed record ResourcePressureQuery()
    : IQuery<object>;

internal sealed class ResourcePressureHandler(
    BrainTables brainTables,
    DiscoveryTables discoveryTables,
    PromiseTables promiseTables,
    LedgerStorage writer)
    : IQueryHandler<ResourcePressureQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ResourcePressureQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<object>.Success(new
            {
                scope = "installation",
                commitments = promiseTables.BrainPromises.ReadResourcePressureCount(),
                nextReview = promiseTables.BrainPromises.ReadResourcePressure(),
                inbox = brainTables.BrainInbox.ReadResourcePressureCount(),
                waitingOperators = brainTables.BrainInbox.ReadResourcePressure(),
                discovery = discoveryTables.DiscoveryItems.ReadResourcePressure(),
                storage = new
                {
                    source = "SQLite",
                    allocatedPages = writer.PageCount,
                    reusablePages = writer.FreePages,
                    pageBytes = writer.PageSize,
                    maximumPages = writer.MaxPages,
                },
            });
    }
}
