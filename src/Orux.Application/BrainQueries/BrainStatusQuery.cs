namespace Orux.Application.BrainQueries;

/// <summary>Requests brain status data.</summary>
public sealed record BrainStatusQuery()
    : IQuery<object>;

internal sealed class BrainStatusHandler(
    IBrainReader brainReader,
    ILedgerReader ledgerReader,
    BrainProfiles Profiles)
    : ISyncQueryHandler<BrainStatusQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(BrainStatusQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            if (brainReader.Config() is not { } config)
                return Result<object>.Success(new { configured = false, enabled = false });
            return Result<object>.Success(new
            {
                configured = true,
                profile = Profiles.SessionProfile(config.Active),
                config.Enabled,
                config.Settings.Identity,
                config.Settings.Instructions,
                config.Settings.HistoryLimit,
                config.Settings.RecallLimit,
                config.Settings.Model,
                config.Settings.Provider,
                config.Active.Workflow,
                config.Active.Version,
                previousVersion = config.Previous?.Version,
                defaultVersion = config.Default.Version,
                config.Failures,
                conversations =
                    brainReader.BrainStatus()
                        .Select(r => new { conversationId = r.Thread, title = r.Message }).ToList(),
            });
        }
    }
}
