namespace Orux.Application.Brain.Queries;

/// <summary>Requests installed settings data.</summary>
public sealed record InstalledSettingsQuery()
    : IQuery<BrainSettings>;

internal sealed class InstalledSettingsHandler(
    IBrainReader brainReader)
    : ISyncQueryHandler<InstalledSettingsQuery, BrainSettings>
{
    /// <inheritdoc />
    public Result<BrainSettings> Handle(
        InstalledSettingsQuery message,
        CancellationToken cancellation)
    {
        return Result<BrainSettings>.Success(brainReader.RequireBrain().Settings);
    }
}
