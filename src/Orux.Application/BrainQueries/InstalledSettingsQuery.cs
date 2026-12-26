using Orux.Core;

namespace Orux.Application.BrainQueries;

internal sealed record InstalledSettingsQuery()
    : IQuery<BrainSettings>;

internal sealed class InstalledSettingsHandler(
    BrainStore brainStore,
    LedgerStorage writer)
    : IQueryHandler<InstalledSettingsQuery, BrainSettings>
{
    /// <inheritdoc />
    public Result<BrainSettings> Handle(
        InstalledSettingsQuery message,
        CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<BrainSettings>.Success(brainStore.RequireBrain().Settings);
    }
}
