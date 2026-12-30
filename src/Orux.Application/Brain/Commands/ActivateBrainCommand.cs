namespace Orux.Application.Brain.Commands;

/// <summary>Requests the activate brain operation.</summary>
public sealed record ActivateBrainCommand(
    string Workflow,
    string Version)
    : ICommand<int>;

internal sealed class ActivateBrainHandler(
    IBrainStore brainStore,
    BrainProfiles Profiles,
    BrainConfiguration ledger)
    : ISyncCommandHandler<ActivateBrainCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ActivateBrainCommand message, CancellationToken cancellation)
    {
        BrainConfig config = brainStore.RequireBrain();
        BrainRevision active =
            ledger.PinBrain(
                message.Workflow,
                message.Version,
                Profiles.CurrentProfile(config.Active));
        return Result<int>.Success(brainStore.Save(
            config with
            {
                Active = active,
                Previous = ledger.LastWorking(config),
                Enabled = BrainHealth.Activated.Enabled,
                Failures = BrainHealth.Activated.Failures,
            }));
    }
}
