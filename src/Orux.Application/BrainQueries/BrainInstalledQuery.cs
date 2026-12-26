namespace Orux.Application.BrainQueries;

internal sealed record BrainInstalledQuery()
    : IQuery<bool>;

internal sealed class BrainInstalledHandler(
    BrainStore brainStore,
    LedgerStorage writer)
    : IQueryHandler<BrainInstalledQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(BrainInstalledQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<bool>.Success(brainStore.Config() != null);
    }
}
