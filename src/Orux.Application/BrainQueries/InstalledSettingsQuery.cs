namespace Orux.Application.BrainQueries;

/// <summary>Requests installed settings data.</summary>
public sealed record InstalledSettingsQuery()
    : IQuery<BrainSettings>;

internal sealed class InstalledSettingsHandler(
    IBrainReader brainReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<InstalledSettingsQuery, BrainSettings>
{
    /// <inheritdoc />
    public Result<BrainSettings> Handle(
        InstalledSettingsQuery message,
        CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<BrainSettings>.Success(brainReader.RequireBrain().Settings);
    }
}
