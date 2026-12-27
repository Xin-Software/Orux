using static Orux.Application.Ledger.BrainConfiguration;
using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the activate brain operation.</summary>
public sealed record ActivateBrainCommand(
    string Workflow,
    string Version)
    : ICommand<int>;

internal sealed class ActivateBrainHandler(
    BrainStore brainStore,
    BrainProfiles Profiles,
    BrainConfiguration ledger)
    : ICommandHandler<ActivateBrainCommand, int>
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
        return Result<int>.Success(brainStore.StoreBrain(
            config with
            {
                Active = active,
                Previous = ledger.LastWorking(config),
                Enabled = true,
                Failures = 0,
            }));
    }
}
